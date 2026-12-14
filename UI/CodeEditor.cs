using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

namespace EasyCreator;

/// <summary>Code editor with syntax colors in VS Code's "Dark+" palette, line numbers, 4-space tabs and
/// auto-indent (Enter keeps the line's indentation, one more level after '{' or ':').</summary>
public sealed class CodeEditor : TextEditor
{
    public CodeEditor(string language, bool readOnly = false)
    {
        FontFamily = Ui.Mono; FontSize = 14;
        Background = Ui.Code; Foreground = Ui.Text;
        BorderBrush = Ui.Border; BorderThickness = new Thickness(1); Padding = new Thickness(4);
        ShowLineNumbers = !readOnly;
        LineNumbersForeground = Ui.Make("#6E7681");
        IsReadOnly = readOnly;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        Options.ConvertTabsToSpaces = true;
        Options.IndentationSize = 4;
        Options.EnableHyperlinks = false;
        Options.EnableEmailHyperlinks = false;
        Options.HighlightCurrentLine = !readOnly;
        TextArea.Caret.CaretBrush = Ui.Text;
        TextArea.SelectionBrush = Ui.Make("#264F78");
        TextArea.SelectionForeground = null;
        TextArea.SelectionBorder = null;
        TextArea.TextView.CurrentLineBackground = Ui.Make("#1A1A20");
        TextArea.TextView.CurrentLineBorder = new Pen(Ui.Make("#26262E"), 1);
        SyntaxHighlighting = Highlighting(language);
        if (!readOnly) TextArea.PreviewKeyDown += IndentOnEnter;
    }

    /// <summary>Caret position, named like TextBox's so callers read the same.</summary>
    public int CaretIndex { get => CaretOffset; set => CaretOffset = value; }

    void IndentOnEnter(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None) return;
        int at = CaretOffset;
        var line = Document.GetLineByOffset(at);
        string before = Document.GetText(line.Offset, at - line.Offset);
        string indent = new(' ', before.Length - before.TrimStart(' ').Length);
        string trimmed = before.TrimEnd();
        if (trimmed.EndsWith('{') || trimmed.EndsWith(':')) indent += "    ";
        Document.Replace(SelectionStart, SelectionLength, "\n" + indent);
        e.Handled = true;
    }

    // ---- Syntax definitions (built once per language) ----

    static readonly Dictionary<string, IHighlightingDefinition?> Cache = new();

    static IHighlightingDefinition? Highlighting(string language)
    {
        if (Cache.TryGetValue(language, out var d)) return d;
        var spec = language switch
        {
            "python" => Python,
            "javascript" => JavaScript,
            "c" => C,
            "csharp" => CSharp,
            _ => null,
        };
        d = spec == null ? null : Load(spec);
        Cache[language] = d;
        return d;
    }

    record Spec(string Name, string LineComment, bool BlockComments, string[] Keywords, string[] Control,
        string[] Types, string[] Constants, string[] Builtins, bool Preprocessor = false, bool TripleQuotes = false);

    static readonly Spec Python = new("Python", "#", false,
        Keywords: new[] { "def", "class", "lambda", "and", "or", "not", "in", "is", "global", "nonlocal", "del", "pass", "async", "await" },
        Control: new[] { "if", "elif", "else", "for", "while", "break", "continue", "return", "try", "except", "finally", "raise", "with", "as", "import", "from", "yield", "assert" },
        Types: new[] { "int", "float", "str", "bool", "list", "dict", "set", "tuple", "object" },
        Constants: new[] { "True", "False", "None", "self" },
        Builtins: new[] { "print", "input", "len", "range", "abs", "min", "max", "sum", "round", "sorted", "enumerate", "zip", "map", "filter", "open", "type", "isinstance" },
        TripleQuotes: true);

    static readonly Spec JavaScript = new("JavaScript", "//", true,
        Keywords: new[] { "var", "let", "const", "function", "class", "new", "typeof", "instanceof", "delete", "void", "in", "of", "async", "await", "extends", "static", "get", "set" },
        Control: new[] { "if", "else", "for", "while", "do", "switch", "case", "default", "break", "continue", "return", "try", "catch", "finally", "throw", "import", "export", "from", "yield" },
        Types: new[] { "Math", "Number", "String", "Array", "Object", "JSON", "console", "Date", "Map", "Set", "Promise" },
        Constants: new[] { "true", "false", "null", "undefined", "this", "NaN", "Infinity" },
        Builtins: new[] { "parseInt", "parseFloat", "isNaN", "prompt", "require" });

    static readonly Spec C = new("C", "//", true,
        Keywords: new[] { "struct", "union", "enum", "typedef", "sizeof", "static", "const", "extern", "volatile", "register", "inline", "unsigned", "signed" },
        Control: new[] { "if", "else", "for", "while", "do", "switch", "case", "default", "break", "continue", "return", "goto" },
        Types: new[] { "int", "char", "float", "double", "long", "short", "void", "bool", "byte", "boolean", "size_t", "uint8_t", "uint16_t", "uint32_t", "int8_t", "int16_t", "int32_t", "String", "FILE" },
        Constants: new[] { "true", "false", "NULL", "HIGH", "LOW", "INPUT", "OUTPUT", "INPUT_PULLUP", "LED_BUILTIN", "A0", "A1", "A2", "A3", "A4", "A5" },
        Builtins: new[] { "printf", "scanf", "puts", "gets", "fgets", "malloc", "free", "strlen", "strcmp", "strcpy", "pinMode", "digitalWrite", "digitalRead", "analogWrite", "analogRead", "delay", "millis", "micros", "map", "constrain", "tone", "noTone", "Serial", "setup", "loop" },
        Preprocessor: true);

    static readonly Spec CSharp = new("CSharp", "//", true,
        Keywords: new[] { "class", "struct", "interface", "enum", "record", "namespace", "using", "public", "private", "protected", "internal", "static", "readonly", "const", "new", "var", "void", "override", "virtual", "abstract", "sealed", "async", "await", "ref", "out", "in", "params", "is", "as", "typeof", "nameof", "get", "set", "init", "operator", "lambda" },
        Control: new[] { "if", "else", "for", "foreach", "while", "do", "switch", "case", "default", "break", "continue", "return", "try", "catch", "finally", "throw", "yield", "when", "goto" },
        Types: new[] { "int", "long", "short", "byte", "float", "double", "decimal", "bool", "char", "string", "object", "dynamic", "uint", "ulong", "Console", "Math", "List", "Dictionary", "Array", "String", "Convert", "DateTime" },
        Constants: new[] { "true", "false", "null", "this", "base" },
        Builtins: Array.Empty<string>());

    // VS Code Dark+ colors.
    const string Keyword = "#569CD6", Control = "#C586C0", Type = "#4EC9B0", Constant = "#569CD6", Function = "#DCDCAA",
        Str = "#CE9178", Num = "#B5CEA8", Comment = "#6A9955", Preproc = "#C586C0", Escape = "#D7BA7D";

    static IHighlightingDefinition Load(Spec s)
    {
        static string Words(string color, IEnumerable<string> words) => !words.Any() ? "" :
            $"<Keywords foreground=\"{color}\">{string.Concat(words.Select(w => $"<Word>{w}</Word>"))}</Keywords>";

        string block = s.BlockComments ? "<Span color=\"Comment\" multiline=\"true\"><Begin>/\\*</Begin><End>\\*/</End></Span>" : "";
        string triple = s.TripleQuotes
            ? "<Span color=\"String\" multiline=\"true\"><Begin>\"\"\"</Begin><End>\"\"\"</End></Span>" +
              "<Span color=\"String\" multiline=\"true\"><Begin>'''</Begin><End>'''</End></Span>"
            : "";
        string preproc = s.Preprocessor ? "<Rule color=\"Preproc\">^\\s*\\#\\s*\\w+</Rule>" +
            "<Span color=\"String\"><Begin>(?&lt;=\\#include\\s*)&lt;</Begin><End>&gt;</End></Span>" : "";
        string template = s.Name == "JavaScript" ? "<Span color=\"String\" multiline=\"true\"><Begin>`</Begin><End>`</End></Span>" : "";

        string xshd = $@"<?xml version=""1.0""?>
<SyntaxDefinition name=""{s.Name}"" xmlns=""http://icsharpcode.net/sharpdevelop/syntaxdefinition/2008"">
  <Color name=""Comment"" foreground=""{Comment}"" />
  <Color name=""String"" foreground=""{Str}"" />
  <Color name=""Escape"" foreground=""{Escape}"" />
  <Color name=""Preproc"" foreground=""{Preproc}"" />
  <RuleSet name=""Str"">
    <Rule color=""Escape"">\\.</Rule>
  </RuleSet>
  <RuleSet>
    <Span color=""Comment""><Begin>{System.Security.SecurityElement.Escape(System.Text.RegularExpressions.Regex.Escape(s.LineComment))}</Begin></Span>
    {block}{triple}{preproc}{template}
    <Span color=""String"" ruleSet=""Str""><Begin>""</Begin><End>""</End></Span>
    <Span color=""String"" ruleSet=""Str""><Begin>'</Begin><End>'</End></Span>
    {Words(Control, s.Control)}
    {Words(Keyword, s.Keywords)}
    {Words(Type, s.Types)}
    {Words(Constant, s.Constants)}
    {Words(Function, s.Builtins)}
    <Rule foreground=""{Num}"">\b0[xX][0-9a-fA-F]+|\b\d+(\.\d+)?([eE][+-]?\d+)?[fFlLuU]*\b</Rule>
    <Rule foreground=""{Function}"">\b[A-Za-z_]\w*(?=\s*\()</Rule>
  </RuleSet>
</SyntaxDefinition>";
        using var reader = XmlReader.Create(new StringReader(xshd));
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }
}
