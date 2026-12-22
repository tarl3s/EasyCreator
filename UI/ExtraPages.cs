using System.Windows;
using System.Windows.Controls;

namespace EasyCreator;

/// <summary>Medals and streak, the optional account, and the track review.</summary>
public static class ExtraPages
{
    static TextBlock Big(string s) => Ui.Label(s, 30, Ui.Accent, true);

    public static UIElement Medals(MainWindow w)
    {
        Achievements.Update(Progress.Current);
        var body = new StackPanel();
        var stats = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (big, small) in new[]
        {
            ("🔥 " + Achievements.Streak(Progress.Current), L.T("dias seguidos")),
            ("⭐ " + Achievements.BestStreak(Progress.Current), L.T("melhor sequência")),
            ($"🏅 {Progress.Current.Earned.Count}/{Achievements.All.Length}", L.T("conquistas")),
        })
        {
            var s = new StackPanel { Margin = new Thickness(0, 0, 32, 0) };
            s.Children.Add(Big(big)); s.Children.Add(Ui.Label(small, 13, Ui.TextDim));
            stats.Children.Add(s);
        }
        var head = new StackPanel();
        head.Children.Add(stats);
        head.Children.Add(Ui.Label(L.T("Termine uma lição ou acerte um exercício por dia para manter a sequência."), 13, Ui.TextDim));
        var hc = Ui.Card(head); hc.Margin = new Thickness(0, 0, 0, 16);
        body.Children.Add(hc);
        var wrap = new WrapPanel();
        foreach (var a in Achievements.All)
        {
            bool on = Progress.Current.Earned.Contains(a.Id);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(Ui.Label(a.Icon, 30));
            var t = new StackPanel { Margin = new Thickness(12, 0, 0, 0), Width = 190 };
            t.Children.Add(Ui.Label(L.T(a.Title), 15, bold: true));
            t.Children.Add(Ui.Label(L.T(a.Description), 12, Ui.TextDim));
            row.Children.Add(t);
            var c = Ui.Card(row); c.Margin = new Thickness(0, 0, 12, 12); c.Opacity = on ? 1 : 0.4;
            wrap.Children.Add(c);
        }
        body.Children.Add(wrap);
        return Pages.Framed(w, L.T("Conquistas"), "", body);
    }

    public static UIElement AccountPage(MainWindow w)
    {
        var body = new StackPanel { MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Left };
        var msg = Ui.Label("", 14, Ui.Good);
        void Say(string s, bool bad = false) { msg.Text = s; msg.Foreground = bad ? Ui.Bad : Ui.Good; }
        if (!Account.Configured)
            body.Children.Add(Ui.Label(L.T("As contas ainda não estão disponíveis. Seu progresso fica salvo neste aparelho."), 15, Ui.TextDim));
        else if (Account.Current is { } acc)
        {
            body.Children.Add(Ui.Label(L.F("Conectado como {0} ({1}).", acc.Name, acc.Email), 15));
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            var sync = Ui.Button(L.T("Sincronizar agora"), Ui.Accent, Ui.OnAccent);
            sync.Click += async (_, _) =>
            {
                sync.IsEnabled = false;
                bool ok = await acc.Sync();
                sync.IsEnabled = true;
                Say(ok ? L.T("Progresso sincronizado.") : L.T("Não foi possível sincronizar agora. Tente mais tarde."), !ok);
            };
            var outB = Ui.Button(L.T("Sair")); outB.Margin = new Thickness(8, 0, 0, 0);
            outB.Click += (_, _) => { Account.SignOut(); w.Back(); };
            row.Children.Add(sync); row.Children.Add(outB);
            body.Children.Add(row);
        }
        else
        {
            string mode = "in";
            var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var form = new StackPanel();
            TextBox Box(string hint)
            {
                form.Children.Add(Ui.Label(hint, 13, Ui.TextDim));
                var b = new TextBox { FontSize = 15, Background = Ui.Code, Foreground = Ui.Text, CaretBrush = Ui.Text, BorderBrush = Ui.Border, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 2, 0, 8) };
                form.Children.Add(b); return b;
            }
            PasswordBox Pass(string hint)
            {
                form.Children.Add(Ui.Label(hint, 13, Ui.TextDim));
                var b = new PasswordBox { FontSize = 15, Background = Ui.Code, Foreground = Ui.Text, CaretBrush = Ui.Text, BorderBrush = Ui.Border, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 2, 0, 8) };
                form.Children.Add(b); return b;
            }
            void Build()
            {
                form.Children.Clear();
                TextBox? name = mode == "up" ? Box(L.T("Nome de usuário")) : null;
                TextBox? email = mode == "reset" ? null : Box(mode == "up" ? L.T("E-mail") : L.T("E-mail ou nome de usuário"));
                if (mode == "reset") form.Children.Add(Ui.Label(L.T("Abra o e-mail que enviamos e copie o código (ou o link inteiro) aqui."), 13, Ui.TextDim));
                TextBox? code = mode == "reset" ? Box(L.T("Código de recuperação")) : null;
                PasswordBox? pass = mode != "forgot" ? Pass(mode == "reset" ? L.T("Nova senha") : L.T("Senha")) : null;
                var go = Ui.Button(mode switch { "up" => L.T("Criar conta"), "forgot" => L.T("Enviar código"), "reset" => L.T("Trocar senha"), _ => L.T("Entrar") }, Ui.Accent, Ui.OnAccent);
                go.HorizontalAlignment = HorizontalAlignment.Left;
                go.Click += async (_, _) =>
                {
                    go.IsEnabled = false; Say("");
                    try
                    {
                        switch (mode)
                        {
                            case "up": await Account.SignUp(name!.Text, email!.Text, pass!.Password); w.Back(); return;
                            case "in": await Account.SignIn(email!.Text, pass!.Password); w.Back(); return;
                            case "forgot": await Account.SendRecovery(email!.Text); mode = "reset"; Build(); Say(L.T("Enviamos um e-mail com o código de recuperação.")); return;
                            case "reset": await Account.ResetPassword(code!.Text, pass!.Password); mode = "in"; Build(); Say(L.T("Senha trocada. Agora é só entrar.")); return;
                        }
                    }
                    catch (AccountException e) { Say(e.Message, true); }
                    go.IsEnabled = true;
                };
                form.Children.Add(go);
            }
            foreach (var (m, label) in new[] { ("in", L.T("Entrar")), ("up", L.T("Criar conta")), ("forgot", L.T("Esqueci a senha")) })
            {
                var b = Ui.Button(label); b.Margin = new Thickness(0, 0, 8, 0);
                b.Click += (_, _) => { mode = m; Say(""); Build(); };
                tabs.Children.Add(b);
            }
            body.Children.Add(tabs);
            body.Children.Add(form);
            Build();
        }
        msg.Margin = new Thickness(0, 10, 0, 0);
        body.Children.Add(msg);
        return Pages.Framed(w, L.T("Conta"), L.T("Opcional: com uma conta, seu progresso fica igual em todos os seus aparelhos."), body);
    }

    public static UIElement ReviewPage(MainWindow w, Track t)
    {
        var body = new StackPanel();
        var items = Review.Make(t);
        var answers = new List<Func<string>>();
        var feedbacks = new List<StackPanel>();
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            var p = new StackPanel();
            p.Children.Add(Ui.Label($"{i + 1}. {it.LessonTitle}", 13, Ui.TextDim, true));
            p.Children.Add(Markdown.Render(it.Prompt));
            if (it.Code.Length > 0) { var cb = Ui.CodeBox(true); cb.Text = it.Code; p.Children.Add(cb); }
            answers.Add(ExerciseView.QuestionInput(it.Question, p));
            var fb = new StackPanel(); feedbacks.Add(fb); p.Children.Add(fb);
            var c = Ui.Card(p); c.Margin = new Thickness(0, 0, 0, 12);
            body.Children.Add(c);
        }
        if (items.Count == 0) body.Children.Add(Ui.Label(L.T("Termine algumas lições desta trilha para liberar a revisão."), 15, Ui.TextDim));
        else
        {
            var check = Ui.Button(L.T("Conferir respostas"), Ui.Accent, Ui.OnAccent);
            check.HorizontalAlignment = HorizontalAlignment.Left;
            var result = new StackPanel();
            check.Click += (_, _) =>
            {
                int right = 0;
                for (int i = 0; i < items.Count; i++)
                {
                    bool ok = items[i].Question.IsCorrect(answers[i]());
                    if (ok) right++;
                    feedbacks[i].Children.Clear();
                    feedbacks[i].Children.Add(Ui.Label(ok ? L.T("✓ Correto!") : L.T("✗ Errado."), 15, ok ? Ui.Good : Ui.Bad, true));
                    if (items[i].Explanation.Length > 0) feedbacks[i].Children.Add(Markdown.Render(items[i].Explanation));
                }
                if (right == items.Count) Progress.Current.Flags.Add("review-perfect");
                var fresh = Progress.Current.Touch();
                result.Children.Clear();
                result.Children.Add(Ui.Label(L.F("Você acertou {0} de {1}.", right, items.Count), 17, bold: true));
                foreach (var a in fresh) result.Children.Add(Ui.Label(a.Icon + " " + L.F("Conquista desbloqueada: {0}", L.T(a.Title)), 15, Ui.Accent, true));
                var again = Ui.Button(L.T("Nova revisão"), Ui.Accent, Ui.OnAccent);
                again.HorizontalAlignment = HorizontalAlignment.Left;
                again.Click += (_, _) => w.Refresh();
                result.Children.Add(again);
                check.IsEnabled = false;
            };
            body.Children.Add(check);
            body.Children.Add(result);
        }
        return Pages.Framed(w, "🧠 " + L.T("Revisão"), L.F("{0}: perguntas rápidas sobre as lições que você já fez.", t.Title), body);
    }
}
