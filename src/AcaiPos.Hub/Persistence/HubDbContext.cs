using AcaiPos.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Hub.Persistence;

public sealed class HubDbContext : DbContext
{
    public HubDbContext(DbContextOptions<HubDbContext> options) : base(options)
    {
    }

    public DbSet<EspelhoCategoria> Categorias => Set<EspelhoCategoria>();
    public DbSet<EspelhoProduto> Produtos => Set<EspelhoProduto>();
    public DbSet<EspelhoForma> Formas => Set<EspelhoForma>();
    public DbSet<EspelhoPessoa> Pessoas => Set<EspelhoPessoa>();
    public DbSet<EspelhoPessoaEndereco> PessoaEnderecos => Set<EspelhoPessoaEndereco>();
    public DbSet<EspelhoUsuario> Usuarios => Set<EspelhoUsuario>();
    public DbSet<CursorDescida> Cursores => Set<CursorDescida>();
    public DbSet<Orcamento> Orcamentos => Set<Orcamento>();
    public DbSet<OrcamentoItem> ItensOrcamento => Set<OrcamentoItem>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<PedidoItem> ItensPedido => Set<PedidoItem>();
    public DbSet<AjustePedidoHub> AjustesPedido => Set<AjustePedidoHub>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EspelhoCategoria>(builder =>
        {
            builder.ToTable("Categorias");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Name).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<EspelhoProduto>(builder =>
        {
            builder.ToTable("Produtos");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Sku).HasMaxLength(40).IsRequired();
            builder.Property(x => x.Barcode).HasMaxLength(60);
            builder.Property(x => x.SalePrice).HasPrecision(18, 2);
            builder.Property(x => x.StockQuantity).HasPrecision(18, 3);
        });

        modelBuilder.Entity<EspelhoForma>(builder =>
        {
            builder.ToTable("FormasPagamento");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Descricao).HasMaxLength(50).IsRequired();
        });

        modelBuilder.Entity<EspelhoPessoa>(builder =>
        {
            builder.ToTable("Pessoas");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Nome).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Papel).HasMaxLength(20).IsRequired();
            builder.Property(x => x.Documento).HasMaxLength(14);
            builder.Property(x => x.Telefone).HasMaxLength(15);
            builder.Property(x => x.TelefoneSecundario).HasMaxLength(15);
        });

        modelBuilder.Entity<EspelhoPessoaEndereco>(builder =>
        {
            builder.ToTable("PessoaEnderecos");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Apelido).HasMaxLength(40);
            builder.Property(x => x.Logradouro).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Numero).HasMaxLength(20).IsRequired();
            builder.Property(x => x.Complemento).HasMaxLength(60);
            builder.Property(x => x.Bairro).HasMaxLength(80).IsRequired();
            builder.Property(x => x.Cidade).HasMaxLength(80).IsRequired();
            builder.Property(x => x.Uf).HasMaxLength(2).IsRequired();
            builder.Property(x => x.Cep).HasMaxLength(8).IsRequired();
            builder.Property(x => x.Ibge).HasMaxLength(7);
            builder.HasIndex(x => x.PessoaId);
        });

        modelBuilder.Entity<EspelhoUsuario>(builder =>
        {
            builder.ToTable("Usuarios");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Nome).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Username).HasMaxLength(60).IsRequired();
            builder.Property(x => x.PinHash).HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<CursorDescida>(builder =>
        {
            builder.ToTable("CursorDescida");
            builder.HasKey(x => x.Id);
        });

        modelBuilder.Entity<Orcamento>(builder =>
        {
            builder.ToTable("Orcamentos");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Situacao).HasConversion<int>();
            builder.Property(x => x.ClienteNome).HasMaxLength(120);
            builder.Property(x => x.VendedorNome).HasMaxLength(120);
            builder.Property(x => x.FormaPagamentoDescricao).HasMaxLength(50);
            builder.HasMany(x => x.Itens)
                .WithOne()
                .HasForeignKey(x => x.OrcamentoId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<Pedido>(builder =>
        {
            builder.ToTable("Pedidos");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Canal).HasConversion<int>();
            builder.Property(x => x.Status).HasConversion<int>();
            builder.Property(x => x.TipoEntrega).HasConversion<int>();
            builder.Property(x => x.Pagamento).HasConversion<int>();
            builder.Property(x => x.MomentoPix).HasConversion<int>();
            builder.Property(x => x.CobrancaPix).HasConversion<int>();
            builder.Property(x => x.ReferenciaPix).HasMaxLength(40);
            builder.Ignore(x => x.PendenteHub);
            builder.Ignore(x => x.ErroHub);
            builder.Property(x => x.Numero).HasMaxLength(40).IsRequired();
            builder.Property(x => x.NomePlataforma).HasMaxLength(80);
            builder.Property(x => x.ClienteNome).HasMaxLength(120);
            builder.Property(x => x.VendedorNome).HasMaxLength(120);
            builder.Property(x => x.Telefone).HasMaxLength(15);
            builder.Property(x => x.Endereco).HasMaxLength(240);
            builder.Property(x => x.Observacao).HasMaxLength(400);
            builder.Property(x => x.FormaPagamentoDescricao).HasMaxLength(80);
            builder.Property(x => x.Subtotal).HasPrecision(18, 2);
            builder.Property(x => x.Desconto).HasPrecision(18, 2);
            builder.Property(x => x.Acrescimo).HasPrecision(18, 2);
            builder.Property(x => x.Total).HasPrecision(18, 2);
            builder.HasMany(x => x.Itens)
                .WithOne()
                .HasForeignKey(x => x.PedidoId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<PedidoItem>(builder =>
        {
            builder.ToTable("PedidoItens");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.ProductName).HasMaxLength(120).IsRequired();
            builder.Property(x => x.ProductSku).HasMaxLength(40).IsRequired();
            builder.Property(x => x.Quantity).HasPrecision(18, 3);
            builder.Property(x => x.UnitPrice).HasPrecision(18, 2);
            builder.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            builder.Property(x => x.Observacao).HasMaxLength(240);
        });

        modelBuilder.Entity<OrcamentoItem>(builder =>
        {
            builder.ToTable("OrcamentoItens");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.ProductName).HasMaxLength(120).IsRequired();
            builder.Property(x => x.ProductSku).HasMaxLength(40).IsRequired();
            builder.Property(x => x.Quantity).HasPrecision(18, 3);
            builder.Property(x => x.UnitPrice).HasPrecision(18, 2);
            builder.Property(x => x.DiscountAmount).HasPrecision(18, 2);
        });

        modelBuilder.Entity<AjustePedidoHub>(builder =>
        {
            builder.ToTable("AjustePedido");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();
        });
    }
}

public sealed class AjustePedidoHub
{
    public int Id { get; set; }
    public int? AlteracaoApartirDe { get; set; }
}

public sealed class EspelhoCategoria
{
    public Guid Id { get; set; }
    public Guid LojaId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class EspelhoProduto
{
    public Guid Id { get; set; }
    public Guid LojaId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public string? CategoryIdsJson { get; set; }
    public decimal SalePrice { get; set; }
    public decimal StockQuantity { get; set; }
    public bool IsActive { get; set; } = true;
    public string? ImagemVitrine { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class EspelhoForma
{
    public Guid Id { get; set; }
    public Guid LojaId { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public int Ordem { get; set; }
    public bool IsEnable { get; set; } = true;
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class EspelhoPessoaEndereco
{
    public Guid Id { get; set; }
    public Guid PessoaId { get; set; }
    public string? Apelido { get; set; }
    public string Logradouro { get; set; } = string.Empty;
    public string Numero { get; set; } = string.Empty;
    public string? Complemento { get; set; }
    public string Bairro { get; set; } = string.Empty;
    public string Cidade { get; set; } = string.Empty;
    public string Uf { get; set; } = string.Empty;
    public string Cep { get; set; } = string.Empty;
    public string? Ibge { get; set; }
    public bool Entrega { get; set; }
}

public sealed class EspelhoPessoa
{
    public Guid Id { get; set; }
    public Guid LojaId { get; set; }
    public string Papel { get; set; } = string.Empty;
    public string Nome { get; set; } = string.Empty;
    public string? Documento { get; set; }
    public string? Telefone { get; set; }
    public string? TelefoneSecundario { get; set; }
    public byte[]? Foto { get; set; }
    public bool PendenteEnvio { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class EspelhoUsuario
{
    public Guid Id { get; set; }
    public Guid LojaId { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string PinHash { get; set; } = string.Empty;
    public int Papel { get; set; }
    public string? Permissoes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public sealed class CursorDescida
{
    public int Id { get; set; } = 1;
    public Guid LojaId { get; set; }
    public DateTime? CatalogoLidoEm { get; set; }
    public DateTime? ClientesLidoEm { get; set; }
    public DateTime? VendedoresLidoEm { get; set; }
    public DateTime? UsuariosLidoEm { get; set; }
    public bool UsuariosPapelLido { get; set; }
}
