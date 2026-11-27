using Microsoft.EntityFrameworkCore;

namespace Softaway.Api.Persistence;

public sealed class SoftawayDbContext : DbContext
{
    public SoftawayDbContext(DbContextOptions<SoftawayDbContext> options) : base(options)
    {
    }

    public DbSet<Assinatura> Assinaturas => Set<Assinatura>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Assinatura>(builder =>
        {
            builder.ToTable("Assinaturas");
            builder.HasKey(x => x.Cnpj);
            builder.Property(x => x.Cnpj).HasMaxLength(14);
            builder.Property(x => x.Nome).HasMaxLength(160).IsRequired();
            builder.Property(x => x.EnderecoApi).HasMaxLength(300).IsRequired();
        });
    }
}

public sealed class Assinatura
{
    public string Cnpj { get; set; } = string.Empty;
    public string Nome { get; set; } = string.Empty;
    public string EnderecoApi { get; set; } = string.Empty;
    public bool Ativa { get; set; } = true;
    public DateTime? ValidaAte { get; set; }
}
