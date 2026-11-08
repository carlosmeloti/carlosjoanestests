using System.IO;
using System.Text.Json;

namespace AcaiPos.PreVenda;

public sealed class AjustesLocais
{
    public string Endereco { get; set; } = "http://localhost:5080";
    public bool ExibirBlocosProdutos { get; set; } = true;
    public bool ExibirPedidosEmBlocos { get; set; }
    public bool ExibirListaCompleta { get; set; } = true;
    public bool ExibirCategorias { get; set; } = true;
    public bool ExibirPessoasEmLinhas { get; set; }
    public bool ExibirFormaPagamento { get; set; }
    public bool PermitirPrecoItem { get; set; } = true;
    public bool PermitirDescontoItem { get; set; } = true;
    public bool Touchscreen { get; set; } = true;

    public static string Caminho { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AcaiPos",
        "prevenda.json");

    public static AjustesLocais Ler()
    {
        try
        {
            if (!File.Exists(Caminho))
                return new AjustesLocais();

            return JsonSerializer.Deserialize<AjustesLocais>(File.ReadAllText(Caminho)) ?? new AjustesLocais();
        }
        catch (Exception)
        {
            return new AjustesLocais();
        }
    }

    public void Gravar()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Caminho)!);
        File.WriteAllText(Caminho, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
