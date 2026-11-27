using AcaiPos.Management.Imagens;

namespace AcaiPos.Management.Services;

public sealed class SessaoAtual
{
    public string EnderecoApi { get; private set; } = string.Empty;
    public string Token { get; private set; } = string.Empty;
    public string Nome { get; private set; } = string.Empty;
    public string Username { get; private set; } = string.Empty;
    public Guid LojaId { get; private set; }
    public IReadOnlyList<string> Permissoes { get; private set; } = [];

    public bool PodeGerirUsuarios => Permissoes.Contains("usuarios.gerir", StringComparer.Ordinal);
    public bool PodeConsultarFidelidade => Permissoes.Contains("fidelidade.consultar", StringComparer.Ordinal);
    public bool PodeGerirFidelidade => Permissoes.Contains("fidelidade.gerir", StringComparer.Ordinal);
    public bool PodeGerirCatalogo => Permissoes.Contains("catalogo.gerir", StringComparer.Ordinal);

    public void Aplicar(string enderecoApi, SessaoRemota sessao)
    {
        ImagemLogo.Limpar();
        EnderecoApi = enderecoApi.Trim().TrimEnd('/');
        Token = sessao.AccessToken;
        Nome = sessao.Nome;
        Username = sessao.Username;
        LojaId = sessao.LojaId;
        Permissoes = sessao.Permissoes;
    }
}

public sealed class SessaoRemota
{
    public string AccessToken { get; set; } = string.Empty;
    public int ExpiresIn { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public Guid LojaId { get; set; }
    public string Papel { get; set; } = string.Empty;
    public List<string> Permissoes { get; set; } = [];
}

public sealed class UsuarioGestaoItem
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Papel { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

