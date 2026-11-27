using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Entities;

public class ClienteEndereco : Entity
{
    public Guid ClienteId { get; private set; }
    public string? Apelido { get; private set; }
    public string Logradouro { get; private set; } = string.Empty;
    public string Numero { get; private set; } = string.Empty;
    public string? Complemento { get; private set; }
    public string Bairro { get; private set; } = string.Empty;
    public string Cidade { get; private set; } = string.Empty;
    public string Uf { get; private set; } = string.Empty;
    public string Cep { get; private set; } = string.Empty;
    public string? Ibge { get; private set; }
    public bool Entrega { get; private set; }

    private ClienteEndereco()
    {
    }

    public string Rotulo => string.IsNullOrWhiteSpace(Apelido) ? Logradouro : Apelido!;

    public string Texto => MontarTexto(Logradouro, Numero, Complemento, Bairro, Cidade, Uf, Cep);

    public static string MontarTexto(
        string? logradouro,
        string? numero,
        string? complemento,
        string? bairro,
        string? cidade,
        string? uf,
        string? cep)
    {
        var rua = string.Join(", ", new[] { logradouro, numero }.Where(item => !string.IsNullOrWhiteSpace(item)));
        var local = string.Join("/", new[] { cidade, uf }.Where(item => !string.IsNullOrWhiteSpace(item)));
        return string.Join(" - ", new[] { rua, complemento, bairro, local, cep }.Where(item => !string.IsNullOrWhiteSpace(item)));
    }

    public static ClienteEndereco Criar(
        Guid clienteId,
        Guid? id,
        string? apelido,
        string logradouro,
        string? numero,
        string? complemento,
        string? bairro,
        string? cidade,
        string? uf,
        string? cep,
        bool entrega,
        string? ibge = null)
    {
        if (clienteId == Guid.Empty)
            throw new DomainException("Cliente do endereço é obrigatório.");
        if (string.IsNullOrWhiteSpace(logradouro))
            throw new DomainException("Logradouro é obrigatório.");
        if (logradouro.Trim().Length > 120)
            throw new DomainException("Logradouro deve ter no máximo 120 caracteres.");

        var cepDigitos = PessoaRegras.Digitos(cep);
        if (cepDigitos.Length is not (0 or 8))
            throw new DomainException("CEP deve ter 8 dígitos.");

        var estado = (uf ?? string.Empty).Trim().ToUpperInvariant();
        if (estado.Length is not (0 or 2))
            throw new DomainException("UF deve ter 2 letras.");

        var endereco = new ClienteEndereco
        {
            ClienteId = clienteId,
            Apelido = Cortar(apelido, 40),
            Logradouro = logradouro.Trim(),
            Numero = Cortar(numero, 20) ?? string.Empty,
            Complemento = Cortar(complemento, 60),
            Bairro = Cortar(bairro, 80) ?? string.Empty,
            Cidade = Cortar(cidade, 80) ?? string.Empty,
            Uf = estado,
            Cep = cepDigitos,
            Ibge = NormalizarIbge(ibge),
            Entrega = entrega
        };
        if (id is Guid informado && informado != Guid.Empty)
            endereco.AdotarId(informado);
        return endereco;
    }

    public void DefinirEntrega(bool entrega) => Entrega = entrega;

    public void CopiarDe(ClienteEndereco origem)
    {
        Apelido = origem.Apelido;
        Logradouro = origem.Logradouro;
        Numero = origem.Numero;
        Complemento = origem.Complemento;
        Bairro = origem.Bairro;
        Cidade = origem.Cidade;
        Uf = origem.Uf;
        Cep = origem.Cep;
        Ibge = origem.Ibge;
        Entrega = origem.Entrega;
    }

    public static void UmaEntrega(IEnumerable<ClienteEndereco> enderecos)
    {
        var marcado = false;
        foreach (var endereco in enderecos)
        {
            if (!endereco.Entrega)
                continue;
            if (!marcado)
            {
                marcado = true;
                continue;
            }

            endereco.DefinirEntrega(false);
        }
    }

    private static string? NormalizarIbge(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
            return null;
        var digitos = new string(valor.Where(char.IsDigit).Take(7).ToArray());
        return digitos.Length == 0 ? null : digitos;
    }

    private static string? Cortar(string? texto, int limite)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;
        var limpo = texto.Trim();
        if (limpo.Length > limite)
            throw new DomainException($"Texto deve ter no máximo {limite} caracteres.");
        return limpo;
    }
}

public class Cliente : AuditableEntity
{
    public string Nome { get; private set; } = string.Empty;
    public string? Documento { get; private set; }
    public string? Telefone { get; private set; }
    public string? TelefoneSecundario { get; private set; }
    public byte[]? Foto { get; private set; }

    private Cliente()
    {
    }

    public static Cliente Criar(
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto)
    {
        var pessoa = new Cliente();
        pessoa.Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        return pessoa;
    }

    public void Atualizar(string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
    {
        Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        MarkUpdated();
    }

    public void AplicarCentral(
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        DateTime updatedAt,
        DateTime? deletedAt)
    {
        Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        AplicarTrilhaCentral(updatedAt, deletedAt);
    }

    private void Atribuir(string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
        => PessoaRegras.Atribuir(nome, documento, telefone, telefoneSecundario, foto, Definir);

    private void Definir(string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
    {
        Nome = nome;
        Documento = documento;
        Telefone = telefone;
        TelefoneSecundario = telefoneSecundario;
        Foto = foto;
    }
}

public class Vendedor : AuditableEntity
{
    public string Nome { get; private set; } = string.Empty;
    public string? Documento { get; private set; }
    public string? Telefone { get; private set; }
    public string? TelefoneSecundario { get; private set; }
    public byte[]? Foto { get; private set; }
    public decimal Comissao { get; private set; }

    private Vendedor()
    {
    }

    public static Vendedor Criar(
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        decimal comissao = 0)
    {
        var pessoa = new Vendedor();
        pessoa.Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        pessoa.DefinirComissao(comissao);
        return pessoa;
    }

    public void Atualizar(
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        decimal comissao = 0)
    {
        Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        DefinirComissao(comissao);
        MarkUpdated();
    }

    public void AplicarCentral(
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        DateTime updatedAt,
        DateTime? deletedAt,
        decimal comissao = 0)
    {
        Atribuir(nome, documento, telefone, telefoneSecundario, foto);
        DefinirComissao(comissao);
        AplicarTrilhaCentral(updatedAt, deletedAt);
    }

    public void DefinirComissao(decimal percentual)
    {
        var taxa = decimal.Round(percentual, 2);
        if (taxa < 0 || taxa > 100)
            throw new DomainException("Comissão deve ficar entre 0 e 100.");

        Comissao = taxa;
    }

    private void Atribuir(string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
        => PessoaRegras.Atribuir(nome, documento, telefone, telefoneSecundario, foto, Definir);

    private void Definir(string nome, string? documento, string? telefone, string? telefoneSecundario, byte[]? foto)
    {
        Nome = nome;
        Documento = documento;
        Telefone = telefone;
        TelefoneSecundario = telefoneSecundario;
        Foto = foto;
    }
}

public static class PessoaRegras
{
    public const int FotoMaxima = 256 * 1024;

    public static void Atribuir(
        string nome,
        string? documento,
        string? telefone,
        string? telefoneSecundario,
        byte[]? foto,
        Action<string, string?, string?, string?, byte[]?> definir)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome é obrigatório.");
        if (nome.Trim().Length > 120)
            throw new DomainException("Nome deve ter no máximo 120 caracteres.");
        if (foto is { Length: > FotoMaxima })
            throw new DomainException("A foto deve ter no máximo 256 KB.");

        definir(
            nome.Trim(),
            Documento(documento),
            Telefone(telefone),
            Telefone(telefoneSecundario),
            foto is { Length: > 0 } ? foto : null);
    }

    public static string? Documento(string? texto)
    {
        var digitos = Digitos(texto);
        if (digitos.Length == 0)
            return null;
        if (digitos.Length is not (11 or 14))
            throw new DomainException("Documento deve ter 11 ou 14 dígitos.");
        return digitos;
    }

    public static string? Telefone(string? texto)
    {
        var digitos = Digitos(texto);
        if (digitos.Length == 0)
            return null;
        if (digitos.Length > 15)
            throw new DomainException("Telefone deve ter no máximo 15 dígitos.");
        return digitos;
    }

    public static string Digitos(string? texto)
        => new((texto ?? string.Empty).Where(char.IsDigit).ToArray());

    public static bool EhBuscaDeTelefone(string? texto)
    {
        var termo = (texto ?? string.Empty).Trim();
        if (termo.Length == 0 || termo.Any(char.IsLetter))
            return false;

        var temDigito = false;
        foreach (var caractere in termo)
        {
            if (char.IsDigit(caractere))
            {
                temDigito = true;
                continue;
            }

            if (caractere is not (' ' or '+' or '-' or '(' or ')' or '.'))
                return false;
        }

        return temDigito;
    }
}
