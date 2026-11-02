using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Entities;

public class VinculoLoja : Entity
{
    public Guid UsuarioId { get; private set; }
    public Guid LojaId { get; private set; }
    public UserRole Papel { get; private set; }

    private VinculoLoja()
    {
    }

    public static VinculoLoja Criar(Guid usuarioId, Guid lojaId, UserRole papel)
    {
        if (usuarioId == Guid.Empty || lojaId == Guid.Empty)
            throw new DomainException("Usuário e loja são obrigatórios.");

        return new VinculoLoja
        {
            UsuarioId = usuarioId,
            LojaId = lojaId,
            Papel = papel
        };
    }

    public void DefinirPapel(UserRole papel) => Papel = papel;
}
