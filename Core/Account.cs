using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EasyCreator;

/// <summary>Optional account (user name + e-mail + password) that keeps the same progress on every device.
/// Uses Firebase Authentication and Firestore through their REST APIs, so the app and the site share one code path.
/// The app works the same without an account; this only syncs the progress file.</summary>
public sealed class Account
{
    // Public web config of the Firebase project (safe to ship: access is limited by the Firestore rules).
    public const string ApiKey = "AIzaSyCXCVrB7Ysqm6f8VtdCdqEYBfTUOpk13FY";
    public const string ProjectId = "easycreator-589dc";
    public static bool Configured => ApiKey.Length > 0 && ProjectId.Length > 0;

    public string Uid { get; set; } = "";
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    public string RefreshToken { get; set; } = "";

    static Account? _current;
    public static string FilePath => Path.Combine(Path.GetDirectoryName(Progress.FilePath)!, "account.json");
    /// <summary>The signed-in account, or null.</summary>
    public static Account? Current
    {
        get
        {
            if (_current != null || !File.Exists(FilePath)) return _current;
            try { _current = JsonSerializer.Deserialize<Account>(File.ReadAllText(FilePath)); } catch { }
            return _current is { Uid.Length: > 0 } ? _current : _current = null;
        }
    }

    /// <summary>Raised after sign in/out (the web version mirrors the file into the browser's storage).</summary>
    public static event Action? Changed;

    static void Store(Account? a)
    {
        _current = a;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            if (a == null) File.Delete(FilePath); else File.WriteAllText(FilePath, JsonSerializer.Serialize(a));
        }
        catch { }
        Changed?.Invoke();
    }

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    string _idToken = "";
    DateTime _idExpires;

    static string AuthUrl(string op) => $"https://identitytoolkit.googleapis.com/v1/accounts:{op}?key={ApiKey}";

    static async Task<JsonNode> Post(string url, object body)
    {
        HttpResponseMessage res;
        try { res = await Http.PostAsJsonAsync(url, body); }
        catch { throw new AccountException(L.T("Sem conexão com a internet. Tente de novo.")); }
        var text = await res.Content.ReadAsStringAsync();
        JsonNode? json = null;
        try { json = JsonNode.Parse(text); } catch { }
        if (res.IsSuccessStatusCode && json != null) return json;
        throw new AccountException(Friendly(json?["error"]?["message"]?.GetValue<string>() ?? res.StatusCode.ToString()));
    }

    /// <summary>Firebase error codes in plain words.</summary>
    public static string Friendly(string code)
    {
        code = code.Split(' ', ':')[0];
        return code switch
        {
            "EMAIL_EXISTS" => L.T("Já existe uma conta com esse e-mail."),
            "INVALID_EMAIL" => L.T("Esse e-mail não parece válido."),
            "WEAK_PASSWORD" => L.T("A senha precisa ter pelo menos 6 caracteres."),
            "EMAIL_NOT_FOUND" or "INVALID_PASSWORD" or "INVALID_LOGIN_CREDENTIALS" => L.T("E-mail ou senha incorretos."),
            "USER_DISABLED" => L.T("Essa conta foi desativada."),
            "TOO_MANY_ATTEMPTS_TRY_LATER" => L.T("Muitas tentativas. Espere alguns minutos e tente de novo."),
            "EXPIRED_OOB_CODE" or "INVALID_OOB_CODE" => L.T("O código de recuperação é inválido ou expirou. Peça outro."),
            _ => L.F("Não deu certo ({0}). Tente de novo.", code),
        };
    }

    static Account FromAuth(JsonNode r, string name) => new()
    {
        Uid = r["localId"]!.GetValue<string>(),
        Email = r["email"]?.GetValue<string>() ?? "",
        Name = name.Length > 0 ? name : r["displayName"]?.GetValue<string>() ?? "",
        RefreshToken = r["refreshToken"]!.GetValue<string>(),
        _idToken = r["idToken"]!.GetValue<string>(),
        _idExpires = DateTime.UtcNow.AddMinutes(50),
    };

    static string Db => $"https://firestore.googleapis.com/v1/projects/{ProjectId}/databases/(default)/documents";
    /// <summary>User names are unique ignoring case; usernames/&lt;key&gt; holds the e-mail so people can sign in with either.</summary>
    public static string NameKey(string name) => name.Trim().ToLowerInvariant();
    public static bool ValidName(string name) =>
        name.Trim().Length is >= 2 and <= 30 && name.Trim().All(c => char.IsLetterOrDigit(c) || c is '_' or '.' or '-');

    /// <summary>The e-mail of a user name, or null when no one has it. Throws on network failure.</summary>
    static async Task<string?> EmailFor(string name)
    {
        HttpResponseMessage res;
        try { res = await Http.GetAsync($"{Db}/usernames/{Uri.EscapeDataString(NameKey(name))}"); }
        catch { throw new AccountException(L.T("Sem conexão com a internet. Tente de novo.")); }
        if (!res.IsSuccessStatusCode) return null;
        var doc = JsonNode.Parse(await res.Content.ReadAsStringAsync());
        return doc?["fields"]?["email"]?["stringValue"]?.GetValue<string>();
    }

    /// <summary>Claims the user name for this account (only if free). Returns false if someone else has it.</summary>
    async Task<bool> ClaimName()
    {
        if (!ValidName(Name)) return false;
        var body = new { fields = new { email = new { stringValue = Email }, uid = new { stringValue = Uid }, name = new { stringValue = Name } } };
        using var req = new HttpRequestMessage(HttpMethod.Patch, $"{Db}/usernames/{Uri.EscapeDataString(NameKey(Name))}?currentDocument.exists=false") { Content = JsonContent.Create(body) };
        req.Headers.Authorization = new("Bearer", await Token());
        try { return (await Http.SendAsync(req)).IsSuccessStatusCode; } catch { return false; }
    }

    public static async Task<Account> SignUp(string name, string email, string password)
    {
        name = name.Trim();
        if (!ValidName(name)) throw new AccountException(L.T("O nome de usuário precisa ter de 2 a 30 letras, números, _ . ou -, sem espaços."));
        if (await EmailFor(name) != null) throw new AccountException(L.T("Esse nome de usuário já está em uso. Escolha outro."));
        var r = await Post(AuthUrl("signUp"), new { email = email.Trim(), password, returnSecureToken = true });
        var a = FromAuth(r, name);
        try { await Post(AuthUrl("update"), new { idToken = a._idToken, displayName = name, returnSecureToken = false }); } catch { }
        await a.ClaimName();
        Store(a);
        await a.Sync();
        return a;
    }

    /// <summary>Signs in with the e-mail or the user name.</summary>
    public static async Task<Account> SignIn(string login, string password)
    {
        var email = login.Trim();
        if (!email.Contains('@'))
            email = await EmailFor(email) ?? throw new AccountException(L.T("Não existe conta com esse nome de usuário."));
        var r = await Post(AuthUrl("signInWithPassword"), new { email, password, returnSecureToken = true });
        var a = FromAuth(r, "");
        Store(a);
        if (a.Name.Length > 0) await a.ClaimName(); // accounts made before user-name sign in
        await a.Sync();
        return a;
    }

    /// <summary>Sends the recovery e-mail. It contains a code (the oobCode in the link) the student pastes back here.</summary>
    public static async Task SendRecovery(string login)
    {
        var email = login.Trim();
        if (!email.Contains('@'))
            email = await EmailFor(email) ?? throw new AccountException(L.T("Não existe conta com esse nome de usuário."));
        await Post(AuthUrl("sendOobCode"), new { requestType = "PASSWORD_RESET", email });
    }

    /// <summary>Sets a new password with the code from the recovery e-mail (the whole link also works).</summary>
    public static async Task ResetPassword(string code, string newPassword)
    {
        code = code.Trim();
        var i = code.IndexOf("oobCode=", StringComparison.Ordinal);
        if (i >= 0) { code = code[(i + 8)..]; var amp = code.IndexOf('&'); if (amp >= 0) code = code[..amp]; code = Uri.UnescapeDataString(code); }
        await Post(AuthUrl("resetPassword"), new { oobCode = code, newPassword });
    }

    public static void SignOut() => Store(null);

    async Task<string> Token()
    {
        if (_idToken.Length > 0 && DateTime.UtcNow < _idExpires) return _idToken;
        var r = await Post($"https://securetoken.googleapis.com/v1/token?key={ApiKey}",
            new { grant_type = "refresh_token", refresh_token = RefreshToken });
        _idToken = r["id_token"]!.GetValue<string>();
        _idExpires = DateTime.UtcNow.AddMinutes(50);
        var newRefresh = r["refresh_token"]?.GetValue<string>();
        if (newRefresh != null && newRefresh != RefreshToken) { RefreshToken = newRefresh; Store(this); }
        return _idToken;
    }

    string DocUrl => $"https://firestore.googleapis.com/v1/projects/{ProjectId}/databases/(default)/documents/progress/{Uid}";

    /// <summary>Downloads the saved progress, merges it with this device's, and uploads the result. Never throws.</summary>
    public async Task<bool> Sync()
    {
        try
        {
            var token = await Token();
            using var get = new HttpRequestMessage(HttpMethod.Get, DocUrl);
            get.Headers.Authorization = new("Bearer", token);
            var res = await Http.SendAsync(get);
            if (res.IsSuccessStatusCode)
            {
                var doc = JsonNode.Parse(await res.Content.ReadAsStringAsync());
                var json = doc?["fields"]?["data"]?["stringValue"]?.GetValue<string>();
                var remote = json == null ? null : Progress.FromJson(json);
                if (remote != null)
                {
                    Progress.Current.Merge(remote); Achievements.Update(Progress.Current);
                    _merging = true;
                    try { Progress.Current.Save(); } finally { _merging = false; }
                    Merged?.Invoke();
                }
                if (Name.Length == 0) Name = doc?["fields"]?["name"]?["stringValue"]?.GetValue<string>() ?? "";
            }
            else if (res.StatusCode != System.Net.HttpStatusCode.NotFound) return false;
            var body = new { fields = new { data = new { stringValue = Progress.Current.ToJson() }, name = new { stringValue = Name } } };
            using var patch = new HttpRequestMessage(HttpMethod.Patch, DocUrl) { Content = JsonContent.Create(body) };
            patch.Headers.Authorization = new("Bearer", token);
            return (await Http.SendAsync(patch)).IsSuccessStatusCode;
        }
        catch { return false; }
    }

    static bool _pushing, _again, _merging;
    /// <summary>Raised when progress from another device arrived (pages refresh their counts).</summary>
    public static event Action? Merged;
    /// <summary>Uploads after a change (coalesced); call after Progress.Save. Does nothing when signed out.</summary>
    public static async void PushSoon()
    {
        if (Current == null || !Configured || _merging) return;
        if (_pushing) { _again = true; return; }
        _pushing = true;
        try
        {
            do { _again = false; await Task.Delay(1500); await Current!.Sync(); } while (_again && Current != null);
        }
        catch { }
        finally { _pushing = false; }
    }
}

public sealed class AccountException(string message) : Exception(message);
