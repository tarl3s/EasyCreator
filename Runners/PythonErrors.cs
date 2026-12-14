namespace EasyCreator.Runners;

/// <summary>Friendly Python error messages, shared by the desktop runner (IronPython) and the web runner (Pyodide).</summary>
public static class PythonErrors
{
    public static string Syntax(bool indentation, int line, int column, string message)
    {
        var head = indentation
            ? L.F("Erro de indentação na linha {0}, coluna {1}: {2}", line, column, message)
            : L.F("Erro de sintaxe na linha {0}, coluna {1}: {2}", line, column, message);
        var tip = indentation
            ? L.T("Em Python os espaços no começo da linha definem os blocos: use sempre a mesma quantidade (4 espaços) dentro de if, for, while e def.")
            : L.T("O código não pôde ser lido. Confira parênteses, aspas, dois-pontos (:) no fim de if/for/while/def e a indentação.");
        return head + "\n" + tip;
    }

    /// <summary>An exception while running; <paramref name="line"/> is the last line of main.py in the traceback (0 = unknown).</summary>
    public static string Runtime(int line, string typeName, string message)
    {
        var head = line > 0 ? L.F("Erro na linha {0}: {1}: {2}", line, typeName, message) : L.F("Erro: {0}: {1}", typeName, message);
        var tip = Explain(typeName);
        return tip.Length > 0 ? head + "\n" + tip : head;
    }

    public static string Exit(object? code, string? other) =>
        other != null ? L.F("O programa encerrou com sys.exit: {0}", other) : L.F("O programa encerrou com sys.exit({0}).", code);

    public static string Explain(string pythonError) => pythonError switch
    {
        "ZeroDivisionError" => L.T("Divisão por zero: o divisor ficou 0. Teste o valor antes de dividir."),
        "NameError" => L.T("Você usou um nome (variável ou função) que não existe. Confira a grafia e se ele foi criado antes de ser usado."),
        "TypeError" => L.T("Operação com tipos incompatíveis — por exemplo, somar texto com número. Lembre que input() devolve texto: converta com int() ou float()."),
        "ValueError" => L.T("Valor inválido para a operação — por exemplo, int('abc'). Confira o que foi lido da entrada."),
        "IndexError" => L.T("Índice fora da lista: as posições vão de 0 até len(lista) - 1."),
        "KeyError" => L.T("Essa chave não existe no dicionário. Use 'in' para testar ou dict.get()."),
        "AttributeError" => L.T("Esse objeto não tem o atributo ou método usado. Confira a grafia e o tipo do valor."),
        "EOFError" => L.T("O programa tentou ler mais entrada (input()) do que o teste forneceu."),
        "RecursionError" or "RuntimeError" => L.T("Pode ser recursão sem fim: confira o caso base da função recursiva."),
        "UnboundLocalError" => L.T("A variável foi usada dentro da função antes de receber um valor."),
        "IndentationError" => L.T("Em Python os espaços no começo da linha definem os blocos: use a mesma quantidade dentro de cada bloco."),
        _ => "",
    };
}
