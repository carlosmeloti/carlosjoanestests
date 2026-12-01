using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class EmitenteNotaViewModel : ObservableObject
{
    private readonly NotaFiscalViewModel _nota;
    private readonly INavigationService _navegacao;

    public EmitenteNotaViewModel(NotaFiscalViewModel nota, INavigationService navegacao)
    {
        _nota = nota;
        _navegacao = navegacao;
        var emitente = nota.EmitenteAtual ?? new EmitentePreviaNota();
        Nome = Texto(emitente.Nome);
        Fantasia = Texto(emitente.Fantasia);
        Documento = FormatarDocumento(emitente.Documento);
        InscricaoEstadual = Texto(emitente.InscricaoEstadual);
        InscricaoEstadualSt = Texto(emitente.InscricaoEstadualSt);
        InscricaoMunicipal = Texto(emitente.InscricaoMunicipal);
        Cnae = Texto(emitente.Cnae);
        Crt = TextoCrt(emitente.Crt);
        Logradouro = Texto(emitente.Logradouro);
        Numero = Texto(emitente.Numero);
        Complemento = Texto(emitente.Complemento);
        Bairro = Texto(emitente.Bairro);
        Municipio = Texto(emitente.Municipio);
        CodigoMunicipio = Texto(emitente.CodigoMunicipio);
        Uf = Texto(emitente.Uf);
        Cep = FormatarCep(emitente.Cep);
        Pais = Texto(emitente.Pais);
        CodigoPais = Texto(emitente.CodigoPais);
        Telefone = FormatarTelefone(emitente.Telefone);
        Cadastrado = nota.FornecedorCadastrado;
    }

    public string Nome { get; }
    public string Fantasia { get; }
    public string Documento { get; }
    public string InscricaoEstadual { get; }
    public string InscricaoEstadualSt { get; }
    public string InscricaoMunicipal { get; }
    public string Cnae { get; }
    public string Crt { get; }
    public string Logradouro { get; }
    public string Numero { get; }
    public string Complemento { get; }
    public string Bairro { get; }
    public string Municipio { get; }
    public string CodigoMunicipio { get; }
    public string Uf { get; }
    public string Cep { get; }
    public string Pais { get; }
    public string CodigoPais { get; }
    public string Telefone { get; }
    public bool Cadastrado { get; }
    public string Situacao => Cadastrado ? "Fornecedor cadastrado" : "Fornecedor novo";
    public Color SituacaoCor => Cadastrado ? Color.FromArgb("#2F9E7A") : Color.FromArgb("#E0A045");

    [RelayCommand]
    private void Voltar() => _navegacao.ShowNotas(_nota);

    private static string Texto(string? valor)
        => string.IsNullOrWhiteSpace(valor) ? "—" : valor.Trim();

    private static string TextoCrt(string? crt) => crt?.Trim() switch
    {
        "1" => "1 — Simples Nacional",
        "2" => "2 — Simples Nacional, excesso de sublimite",
        "3" => "3 — Regime Normal",
        "4" => "4 — MEI",
        null or "" => "—",
        _ => crt!.Trim()
    };

    private static string FormatarDocumento(string? documento)
    {
        var digitos = new string((documento ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digitos.Length == 14)
            return $"{digitos[..2]}.{digitos[2..5]}.{digitos[5..8]}/{digitos[8..12]}-{digitos[12..]}";
        if (digitos.Length == 11)
            return $"{digitos[..3]}.{digitos[3..6]}.{digitos[6..9]}-{digitos[9..]}";
        return Texto(documento);
    }

    private static string FormatarCep(string? cep)
    {
        var digitos = new string((cep ?? string.Empty).Where(char.IsDigit).ToArray());
        return digitos.Length == 8 ? $"{digitos[..5]}-{digitos[5..]}" : Texto(cep);
    }

    private static string FormatarTelefone(string? telefone)
    {
        var digitos = new string((telefone ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digitos.Length == 11)
            return $"({digitos[..2]}) {digitos[2..7]}-{digitos[7..]}";
        if (digitos.Length == 10)
            return $"({digitos[..2]}) {digitos[2..6]}-{digitos[6..]}";
        return Texto(telefone);
    }
}
