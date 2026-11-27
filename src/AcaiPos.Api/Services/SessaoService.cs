using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AcaiPos.Api.Dtos;
using AcaiPos.Api.Persistence;
using AcaiPos.Api.Seguranca;
using AcaiPos.Domain.Autorizacao;
using AcaiPos.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace AcaiPos.Api.Services;

public sealed record ResultadoSessao(SessaoResponse? Resposta, string? Mensagem, int Status);

public sealed class SessaoService
{
    public const int FalhasParaBloquear = 5;
    public static readonly TimeSpan Bloqueio = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan Vida = TimeSpan.FromHours(8);

    private readonly CentralDbContext _db;
    private readonly IConfiguration _configuration;

    public SessaoService(CentralDbContext db, IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
    }

    public async Task<ResultadoSessao> EntrarAsync(SessaoPedido pedido, CancellationToken cancellationToken)
    {
        var username = (pedido.Username ?? string.Empty).Trim().ToLowerInvariant();
        var senha = pedido.Senha ?? string.Empty;
        var invalido = new ResultadoSessao(null, "Usuário ou senha inválidos.", StatusCodes.Status401Unauthorized);
        if (username.Length == 0 || senha.Length == 0)
            return invalido;

        var usuario = await _db.Users.FirstOrDefaultAsync(
            item => item.Username == username && item.DeletedAt == null,
            cancellationToken);
        if (usuario is null || !usuario.IsActive)
            return invalido;

        var senhaHash = _db.Entry(usuario).Property<string?>("SenhaHash").CurrentValue;
        if (string.IsNullOrEmpty(senhaHash))
            return invalido;

        var bloqueadoAte = _db.Entry(usuario).Property<DateTime?>("BloqueadoAte").CurrentValue;
        if (bloqueadoAte is DateTime fim && fim > DateTime.UtcNow)
            return new ResultadoSessao(null, "Usuário bloqueado. Tente mais tarde.", StatusCodes.Status401Unauthorized);

        if (!SegredoHasher.Confere(senha, senhaHash))
        {
            var falhas = _db.Entry(usuario).Property<int>("FalhasAcesso").CurrentValue + 1;
            _db.Entry(usuario).Property("FalhasAcesso").CurrentValue = falhas;
            if (falhas >= FalhasParaBloquear)
            {
                _db.Entry(usuario).Property("BloqueadoAte").CurrentValue = DateTime.UtcNow.Add(Bloqueio);
                await _db.SaveChangesAsync(cancellationToken);
                return new ResultadoSessao(null, "Usuário bloqueado. Tente mais tarde.", StatusCodes.Status401Unauthorized);
            }

            await _db.SaveChangesAsync(cancellationToken);
            return invalido;
        }

        var vinculos = await _db.VinculosLoja
            .Where(item => item.UsuarioId == usuario.Id)
            .ToListAsync(cancellationToken);
        var permitidos = vinculos
            .Where(item => PermissoesDoPapel.Concede(item.Papel, Permissao.GestaoEntrar))
            .ToList();
        if (permitidos.Count == 0)
            return invalido;

        var lojas = permitidos.Select(item => item.LojaId).ToList();
        var lojaId = await _db.Stores
            .Where(item => lojas.Contains(item.Id))
            .OrderBy(item => item.CreatedAt)
            .Select(item => item.Id)
            .FirstAsync(cancellationToken);
        var escolhido = permitidos.First(item => item.LojaId == lojaId);

        _db.Entry(usuario).Property("FalhasAcesso").CurrentValue = 0;
        _db.Entry(usuario).Property("BloqueadoAte").CurrentValue = null;
        await _db.SaveChangesAsync(cancellationToken);
        return new ResultadoSessao(Emitir(usuario, escolhido), null, StatusCodes.Status200OK);
    }

    private SessaoResponse Emitir(User usuario, VinculoLoja vinculo)
    {
        var chave = _configuration["Sync:ChaveAssinatura"]
            ?? throw new InvalidOperationException("Sync:ChaveAssinatura não configurada.");
        var expira = DateTime.UtcNow.Add(Vida);
        var permissoes = PermissoesDoPapel.De(vinculo.Papel);
        var claims = new List<Claim>
        {
            new("sub", usuario.Id.ToString()),
            new("store_id", vinculo.LojaId.ToString()),
            new("papel", vinculo.Papel.ToString()),
            new(Politicas.ClaimUso, Politicas.UsoPessoa)
        };
        claims.AddRange(permissoes.Select(codigo => new Claim("permissao", codigo)));
        var token = new JwtSecurityToken(
            issuer: Politicas.Emissor,
            audience: Politicas.AudienciaPessoa,
            claims: claims,
            expires: expira,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave)),
                SecurityAlgorithms.HmacSha256));

        return new SessaoResponse(
            new JwtSecurityTokenHandler().WriteToken(token),
            (int)Vida.TotalSeconds,
            usuario.Name,
            usuario.Username,
            vinculo.LojaId,
            vinculo.Papel.ToString(),
            permissoes);
    }
}
