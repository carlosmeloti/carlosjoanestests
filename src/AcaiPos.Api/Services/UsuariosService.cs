using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Api.Seguranca;
using AcaiPos.Domain.Autorizacao;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Services;

public sealed class UsuariosService
{
    private readonly CentralDbContext _db;

    public UsuariosService(CentralDbContext db) => _db = db;

    public async Task<UsuarioGestaoItem> InicialAsync(UsuarioInicialRequest pedido, CancellationToken cancellationToken)
    {
        var lojaId = pedido.LojaId;
        await ExigirLojaAsync(lojaId, cancellationToken);
        if (await _db.VinculosLoja.AnyAsync(item => item.LojaId == lojaId, cancellationToken))
            throw new RecusaApiException("A loja já tem usuários.", StatusCodes.Status409Conflict);

        var usuario = await CriarUsuarioAsync(
            lojaId,
            pedido.Nome,
            pedido.Username,
            UserRole.Administrator,
            pedido.Pin,
            pedido.Senha,
            ativo: true,
            cancellationToken);
        return Mapear(usuario, UserRole.Administrator);
    }

    public async Task<PaginaGestao<UsuarioGestaoItem>> ListarAsync(
        Guid lojaId,
        int pagina,
        int tamanho,
        string? termo,
        string? campo,
        CancellationToken cancellationToken)
    {
        var pedido = ConsultaPagina.Normalizar(pagina, tamanho, termo, campo);
        var consulta =
            from vinculo in _db.VinculosLoja
            join usuario in _db.Users on vinculo.UsuarioId equals usuario.Id
            where vinculo.LojaId == lojaId && usuario.DeletedAt == null
            select new { usuario, vinculo };

        if (pedido.Termo is string texto)
        {
            if (pedido.Campo == "id")
            {
                consulta = Guid.TryParse(texto, out var id)
                    ? consulta.Where(item => item.usuario.Id == id)
                    : consulta.Where(item => EF.Functions.Like(item.usuario.Id.ToString(), ConsultaPagina.Contem(texto)));
            }
            else if (pedido.Campo == "nome")
            {
                var padrao = ConsultaPagina.Contem(texto);
                consulta = consulta.Where(item =>
                    EF.Functions.Like(item.usuario.Name, padrao)
                    || EF.Functions.Like(item.usuario.Username, padrao));
            }
            else
            {
                consulta = consulta.Where(item => false);
            }
        }

        var paginaItens = await ConsultaPagina.MaterializarAsync(
            consulta.OrderBy(item => item.usuario.Name),
            pedido.Pagina,
            pedido.Tamanho,
            cancellationToken);
        return new PaginaGestao<UsuarioGestaoItem>
        {
            Itens = paginaItens.Itens.Select(item => Mapear(item.usuario, item.vinculo.Papel)).ToList(),
            Pagina = paginaItens.Pagina,
            Tamanho = paginaItens.Tamanho,
            Total = paginaItens.Total
        };
    }

    public async Task<UsuariosDescida> DescerAsync(Guid lojaId, DateTime? desde, CancellationToken cancellationToken)
    {
        var linhas = await CarregarAsync(lojaId, desde, soVivos: false, cancellationToken);
        return new UsuariosDescida
        {
            Usuarios = linhas.Select(item => new UsuarioDescida
            {
                Id = item.Usuario.Id,
                Nome = item.Usuario.Name,
                Username = item.Usuario.Username,
                PinHash = item.Usuario.PinHash,
                Papel = item.Papel,
                Permissoes = PermissoesDoPapel.De(item.Papel).ToList(),
                IsActive = item.Usuario.IsActive,
                UpdatedAt = item.Usuario.UpdatedAt,
                DeletedAt = item.Usuario.DeletedAt
            }).ToList()
        };
    }

    public async Task<UsuarioGestaoItem> CriarAsync(Guid lojaId, UsuarioPedido pedido, CancellationToken cancellationToken)
    {
        await ExigirLojaAsync(lojaId, cancellationToken);
        var usuario = await CriarUsuarioAsync(
            lojaId,
            pedido.Nome,
            pedido.Username,
            pedido.Papel,
            pedido.Pin,
            pedido.Senha,
            pedido.IsActive,
            cancellationToken);
        return Mapear(usuario, pedido.Papel);
    }

    public async Task<UsuarioGestaoItem> AtualizarAsync(Guid lojaId, Guid id, UsuarioPedido pedido, CancellationToken cancellationToken)
    {
        var vinculo = await _db.VinculosLoja.FirstOrDefaultAsync(
            item => item.UsuarioId == id && item.LojaId == lojaId,
            cancellationToken);
        var usuario = vinculo is null
            ? null
            : await _db.Users.FirstOrDefaultAsync(item => item.Id == id && item.DeletedAt == null, cancellationToken);
        if (vinculo is null || usuario is null)
            throw new RecusaApiException("Usuário não encontrado.", StatusCodes.Status404NotFound);

        var username = NormalizarLogin(pedido.Username);
        if (usuario.Username != username)
        {
            await GarantirLoginLivreAsync(username, usuario.Id, cancellationToken);
            usuario.Renomear(username);
        }

        usuario.Update(pedido.Nome, pedido.Papel, pedido.IsActive);
        if (!string.IsNullOrWhiteSpace(pedido.Pin))
            usuario.UpdatePin(SegredoHasher.Hash(pedido.Pin));
        if (!string.IsNullOrWhiteSpace(pedido.Senha))
        {
            ExigirSenha(pedido.Senha);
            _db.Entry(usuario).Property("SenhaHash").CurrentValue = SegredoHasher.Hash(pedido.Senha);
            _db.Entry(usuario).Property("FalhasAcesso").CurrentValue = 0;
            _db.Entry(usuario).Property("BloqueadoAte").CurrentValue = null;
        }

        await EspalharVinculoAsync(usuario.Id, pedido.Papel, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return Mapear(usuario, pedido.Papel);
    }

    private async Task<List<(User Usuario, UserRole Papel)>> CarregarAsync(
        Guid lojaId,
        DateTime? desde,
        bool soVivos,
        CancellationToken cancellationToken)
    {
        var consulta =
            from vinculo in _db.VinculosLoja
            join usuario in _db.Users on vinculo.UsuarioId equals usuario.Id
            where vinculo.LojaId == lojaId
            select new { usuario, vinculo };

        if (soVivos)
            consulta = consulta.Where(item => item.usuario.DeletedAt == null);
        if (desde is DateTime cursor)
            consulta = consulta.Where(item => item.usuario.UpdatedAt > cursor || item.usuario.DeletedAt > cursor);

        var linhas = await consulta.OrderBy(item => item.usuario.Name).ToListAsync(cancellationToken);
        return linhas.Select(item => (item.usuario, item.vinculo.Papel)).ToList();
    }

    private async Task<User> CriarUsuarioAsync(
        Guid lojaId,
        string nome,
        string username,
        UserRole papel,
        string? pin,
        string? senha,
        bool ativo,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(pin))
            throw new RecusaApiException("PIN é obrigatório.");
        if (!string.IsNullOrWhiteSpace(senha))
            ExigirSenha(senha);

        var login = NormalizarLogin(username);
        await GarantirLoginLivreAsync(login, null, cancellationToken);
        var usuario = User.Create(nome, login, SegredoHasher.Hash(pin), papel);
        if (!ativo)
            usuario.Deactivate();

        _db.Users.Add(usuario);
        _db.Entry(usuario).Property("SenhaHash").CurrentValue = string.IsNullOrWhiteSpace(senha)
            ? null
            : SegredoHasher.Hash(senha);
        _db.Entry(usuario).Property("FalhasAcesso").CurrentValue = 0;
        await EspalharVinculoAsync(usuario.Id, papel, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return usuario;
    }

    private async Task EspalharVinculoAsync(Guid usuarioId, UserRole papel, CancellationToken cancellationToken)
    {
        var lojas = await _db.Stores
            .Where(item => item.DeletedAt == null)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        var vinculos = await _db.VinculosLoja
            .Where(item => item.UsuarioId == usuarioId)
            .ToListAsync(cancellationToken);
        foreach (var loja in lojas)
        {
            var vinculo = vinculos.FirstOrDefault(item => item.LojaId == loja);
            if (vinculo is null)
                _db.VinculosLoja.Add(VinculoLoja.Criar(usuarioId, loja, papel));
            else
                vinculo.DefinirPapel(papel);
        }
    }

    private async Task ExigirLojaAsync(Guid lojaId, CancellationToken cancellationToken)
    {
        if (lojaId == Guid.Empty || !await _db.Stores.AnyAsync(item => item.Id == lojaId && item.DeletedAt == null, cancellationToken))
            throw new RecusaApiException("Loja não encontrada.");
    }

    private async Task GarantirLoginLivreAsync(string username, Guid? ignorar, CancellationToken cancellationToken)
    {
        var existe = await _db.Users.AnyAsync(
            item => item.Username == username && (ignorar == null || item.Id != ignorar),
            cancellationToken);
        if (existe)
            throw new RecusaApiException("Login já cadastrado.", StatusCodes.Status409Conflict);
    }

    private static string NormalizarLogin(string username)
    {
        var login = (username ?? string.Empty).Trim().ToLowerInvariant();
        if (login.Length == 0)
            throw new RecusaApiException("Login é obrigatório.");
        return login;
    }

    private static void ExigirSenha(string senha)
    {
        if (senha.Trim().Length < 8)
            throw new RecusaApiException("Senha deve ter pelo menos 8 caracteres.");
    }

    private static UsuarioGestaoItem Mapear(User usuario, UserRole papel) => new()
    {
        Id = usuario.Id,
        Nome = usuario.Name,
        Username = usuario.Username,
        Papel = papel,
        IsActive = usuario.IsActive,
        Permissoes = PermissoesDoPapel.De(papel).ToList()
    };
}
