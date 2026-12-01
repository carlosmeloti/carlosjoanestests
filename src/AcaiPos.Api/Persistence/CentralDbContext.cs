using AcaiPos.Api.WhatsApp;
using AcaiPos.Domain.Entities;
using AcaiPos.NFe55;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Persistence;

public sealed class CentralDbContext : DbContext
{
    public CentralDbContext(DbContextOptions<CentralDbContext> options) : base(options)
    {
    }

    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<PrecoLoja> PrecosLoja => Set<PrecoLoja>();
    public DbSet<SaldoLoja> SaldosLoja => Set<SaldoLoja>();
    public DbSet<Terminal> Terminals => Set<Terminal>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<DocumentoFiscal> DocumentosFiscais => Set<DocumentoFiscal>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<CashRegister> CashRegisters => Set<CashRegister>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<FormaPagamento> FormasPagamento => Set<FormaPagamento>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<ClienteEndereco> EnderecosCliente => Set<ClienteEndereco>();
    public DbSet<Vendedor> Vendedores => Set<Vendedor>();
    public DbSet<User> Users => Set<User>();
    public DbSet<VinculoLoja> VinculosLoja => Set<VinculoLoja>();
    public DbSet<PedidoCanal> PedidosCanal => Set<PedidoCanal>();
    public DbSet<ItemPedidoCanal> ItensPedidoCanal => Set<ItemPedidoCanal>();
    public DbSet<MensagemWhatsApp> MensagensWhatsApp => Set<MensagemWhatsApp>();
    public DbSet<SessaoWhatsApp> SessoesWhatsApp => Set<SessaoWhatsApp>();
    public DbSet<NumeroWhatsApp> NumerosWhatsApp => Set<NumeroWhatsApp>();
    public DbSet<CashbackPrograma> CashbackProgramas => Set<CashbackPrograma>();
    public DbSet<CashbackRegra> CashbackRegras => Set<CashbackRegra>();
    public DbSet<CashbackCarteira> CashbackCarteiras => Set<CashbackCarteira>();
    public DbSet<CashbackCredito> CashbackCreditos => Set<CashbackCredito>();
    public DbSet<CashbackLancamento> CashbackLancamentos => Set<CashbackLancamento>();
    public DbSet<CashbackReserva> CashbackReservas => Set<CashbackReserva>();
    public DbSet<CashbackAlocacao> CashbackAlocacoes => Set<CashbackAlocacao>();
    public DbSet<CashbackPendencia> CashbackPendencias => Set<CashbackPendencia>();
    public DbSet<CashbackDivergencia> CashbackDivergencias => Set<CashbackDivergencia>();
    public DbSet<Fornecedor> Fornecedores => Set<Fornecedor>();
    public DbSet<VinculoProdutoFornecedor> VinculosProdutoFornecedor => Set<VinculoProdutoFornecedor>();
    public DbSet<EntradaNFe> EntradasNFe => Set<EntradaNFe>();
    public DbSet<ItemEntradaNFe> ItensEntradaNFe => Set<ItemEntradaNFe>();
    public DbSet<CodigoCrt> CodigosCrt => Set<CodigoCrt>();
    public DbSet<SituacaoTributaria> SituacoesTributarias => Set<SituacaoTributaria>();
    public DbSet<ModeloEtiqueta> ModelosEtiqueta => Set<ModeloEtiqueta>();
    public DbSet<ElementoEtiqueta> ElementosEtiqueta => Set<ElementoEtiqueta>();
    public DbSet<SequenciaNFe55> SequenciasNFe55 => Set<SequenciaNFe55>();
    public DbSet<EmissaoNFe55> EmissoesNFe55 => Set<EmissaoNFe55>();
    public DbSet<TentativaEmissaoNFe55> TentativasEmissaoNFe55 => Set<TentativaEmissaoNFe55>();
    public DbSet<CertificadoNFe55> CertificadosNFe55 => Set<CertificadoNFe55>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Empresa>(builder =>
        {
            builder.ToTable("Empresas");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Nome).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Cnpj).HasMaxLength(14);
            builder.Property(x => x.RazaoSocial).HasMaxLength(120);
            builder.Property(x => x.NomeFantasia).HasMaxLength(120);
            builder.Property(x => x.Cnae).HasMaxLength(7);
            builder.Property(x => x.RegimeTributario).HasMaxLength(40);
            builder.Property(x => x.Cep).HasMaxLength(8);
            builder.Property(x => x.Logradouro).HasMaxLength(120);
            builder.Property(x => x.Numero).HasMaxLength(20);
            builder.Property(x => x.Complemento).HasMaxLength(60);
            builder.Property(x => x.NomeBairro).HasMaxLength(80);
            builder.Property(x => x.Localidade).HasMaxLength(80);
            builder.Property(x => x.Uf).HasMaxLength(2);
            builder.Property(x => x.Ibge).HasMaxLength(7);
            builder.Property(x => x.AliquotaPis).HasPrecision(8, 4);
            builder.Property(x => x.AliquotaCofins).HasPrecision(8, 4);
            builder.Property(x => x.Markup).HasPrecision(18, 2);
            builder.Property(x => x.ProximoEan13).HasDefaultValue(0L);
            builder.Property(x => x.ProximoEan8).HasDefaultValue(0);
            builder.HasIndex(x => x.Cnpj).IsUnique();
        });

        modelBuilder.Entity<Store>(builder =>
        {
            builder.ToTable("Stores");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
            builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
            builder.Property<Guid>("EmpresaId").IsRequired();
            builder.Property<string?>("Cnpj").HasMaxLength(14);
            builder.Property(x => x.Logo);
            builder.Property(x => x.EanPadrao).HasDefaultValue(13);
            builder.HasIndex(x => x.Code).IsUnique();
            builder.HasIndex("Cnpj").IsUnique();
            builder.HasIndex("EmpresaId");
        });

        modelBuilder.Entity<PrecoLoja>(builder =>
        {
            builder.ToTable("PrecosLoja");
            builder.HasKey(x => new { x.ProductId, x.LojaId });
            builder.Property(x => x.SalePrice).HasPrecision(18, 2);
            builder.Property(x => x.CostPrice).HasPrecision(18, 2);
        });

        modelBuilder.Entity<SaldoLoja>(builder =>
        {
            builder.ToTable("SaldosLoja");
            builder.HasKey(x => new { x.ProductId, x.LojaId });
            builder.Property(x => x.Quantity).HasPrecision(18, 3);
        });

        modelBuilder.Entity<Terminal>(builder =>
        {
            builder.ToTable("Terminals");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
            builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
            builder.Property<string>("SegredoHash").HasMaxLength(500);
            builder.Property<DateTime?>("SegredoEmitidoEm");
            builder.Ignore(x => x.Store);
            builder.HasIndex(x => new { x.StoreId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<Sale>(builder =>
        {
            builder.ToTable("Sales");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.TicketNumber).HasMaxLength(40).IsRequired();
            builder.Property(x => x.Subtotal).HasPrecision(18, 2);
            builder.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            builder.Property(x => x.SurchargeAmount).HasPrecision(18, 2);
            builder.Property(x => x.Total).HasPrecision(18, 2);
            builder.Property(x => x.Comissao).HasPrecision(18, 2);
            builder.Property(x => x.CashbackValor).HasPrecision(18, 2);
            builder.Property(x => x.CashbackTratamento).HasConversion<int>();
            builder.Property(x => x.Status).HasConversion<int>();
            builder.Property(x => x.Origin).HasConversion<int>();
            builder.Property(x => x.SyncStatus).HasConversion<int>();
            builder.HasIndex(x => x.TicketNumber).IsUnique();
            builder.Ignore(x => x.CashRegister);
            builder.Ignore(x => x.Operator);
            builder.HasMany(x => x.Items)
                .WithOne()
                .HasForeignKey(x => x.SaleId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasMany(x => x.Payments)
                .WithOne()
                .HasForeignKey(x => x.SaleId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
            builder.Navigation(x => x.Payments).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<SaleItem>(builder =>
        {
            builder.ToTable("SaleItems");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.ProductName).HasMaxLength(120).IsRequired();
            builder.Property(x => x.ProductSku).HasMaxLength(40).IsRequired();
            builder.Property(x => x.Quantity).HasPrecision(18, 3);
            builder.Property(x => x.UnitPrice).HasPrecision(18, 2);
            builder.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            builder.Property(x => x.Subtotal).HasPrecision(18, 2);
            builder.Ignore(x => x.Product);
        });

        modelBuilder.Entity<Payment>(builder =>
        {
            builder.ToTable("Payments");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Descricao).HasMaxLength(80).IsRequired();
            builder.Property(x => x.Amount).HasPrecision(18, 2);
            builder.Property(x => x.AmountReceived).HasPrecision(18, 2);
            builder.Property(x => x.ChangeAmount).HasPrecision(18, 2);
            builder.Property(x => x.Status).HasConversion<int>();
        });

        modelBuilder.Entity<DocumentoFiscal>(builder =>
        {
            builder.ToTable("DocumentosFiscais");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property<Guid>("StoreId").IsRequired();
            builder.Property<Guid>("TerminalId").IsRequired();
            builder.Property(x => x.Chave).HasMaxLength(44);
            builder.Property(x => x.Protocolo).HasMaxLength(20);
            builder.Property(x => x.ProtocoloCancelamento).HasMaxLength(20);
            builder.Property(x => x.CStat).HasMaxLength(10);
            builder.Property(x => x.Motivo).HasMaxLength(500);
            builder.Property(x => x.QrCode).HasMaxLength(1000);
            builder.Property(x => x.UrlChave).HasMaxLength(300);
            builder.Property(x => x.Status).HasConversion<int>();
            builder.Property(x => x.SyncStatus).HasConversion<int>();
            builder.HasIndex("StoreId");
            builder.HasIndex(x => x.SaleId);
            builder.HasIndex(x => x.Chave);
        });

        modelBuilder.Entity<CashRegister>(builder =>
        {
            builder.ToTable("CashRegisters");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.OpeningAmount).HasPrecision(18, 2);
            builder.Property(x => x.CountedAmount).HasPrecision(18, 2);
            builder.Property(x => x.ExpectedAmount).HasPrecision(18, 2);
            builder.Property(x => x.DifferenceAmount).HasPrecision(18, 2);
            builder.Property(x => x.Status).HasConversion<int>();
            builder.Property(x => x.SyncStatus).HasConversion<int>();
            builder.Property(x => x.ClosingNotes).HasMaxLength(500);
            builder.Ignore(x => x.Terminal);
            builder.Ignore(x => x.Operator);
            builder.Ignore(x => x.Movements);
        });

        modelBuilder.Entity<CashMovement>(builder =>
        {
            builder.ToTable("CashMovements");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Amount).HasPrecision(18, 2);
            builder.Property(x => x.Reason).HasMaxLength(250).IsRequired();
            builder.Property(x => x.Type).HasConversion<int>();
            builder.Property(x => x.SyncStatus).HasConversion<int>();
        });

        modelBuilder.Entity<StockMovement>(builder =>
        {
            builder.ToTable("StockMovements");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Quantity).HasPrecision(18, 3);
            builder.Property(x => x.PreviousQuantity).HasPrecision(18, 3);
            builder.Property(x => x.ResultingQuantity).HasPrecision(18, 3);
            builder.Property(x => x.Reason).HasMaxLength(250).IsRequired();
            builder.Property(x => x.Observacao).HasMaxLength(250);
            builder.Property(x => x.Type).HasConversion<int>();
            builder.Property(x => x.SyncStatus).HasConversion<int>();
            builder.Ignore(x => x.Product);
        });

        modelBuilder.Entity<Category>(builder =>
        {
            builder.ToTable("Categories");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property<Guid>("EmpresaId").IsRequired();
            builder.Property(x => x.Name).HasMaxLength(80).IsRequired();
            builder.Property(x => x.Description).HasMaxLength(250);
            builder.Property(x => x.SyncStatus).HasConversion<int>();
            builder.HasIndex("EmpresaId", nameof(Category.Name)).IsUnique();
        });

        modelBuilder.Entity<Product>(builder =>
        {
            builder.ToTable("Products");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property<Guid>("EmpresaId").IsRequired();
            builder.Ignore(x => x.SalePrice);
            builder.Ignore(x => x.CostPrice);
            builder.Ignore(x => x.StockQuantity);
            builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Sku)
                .HasMaxLength(40)
                .IsRequired(false)
                .HasConversion(
                    valor => string.IsNullOrWhiteSpace(valor) ? null : valor,
                    valor => valor ?? string.Empty);
            builder.Property(x => x.Barcode).HasMaxLength(60);
            builder.Property(x => x.UnitOfMeasure).HasMaxLength(10).IsRequired();
            builder.Property(x => x.Ncm).HasMaxLength(8).IsRequired();
            builder.Property(x => x.Cfop).HasMaxLength(4).IsRequired();
            builder.Property(x => x.Csosn).HasMaxLength(3).IsRequired();
            builder.Property(x => x.Cest).HasMaxLength(7);
            builder.Property(x => x.PisCst).HasMaxLength(2).IsRequired();
            builder.Property(x => x.CofinsCst).HasMaxLength(2).IsRequired();
            builder.Property(x => x.IbsCbsCst).HasMaxLength(3).IsRequired();
            builder.Property(x => x.CClassTrib).HasMaxLength(6).IsRequired();
            builder.Property(x => x.IcmsCst).HasMaxLength(2).IsRequired();
            builder.Property(x => x.AliquotaIcms).HasPrecision(8, 4);
            builder.Property(x => x.SyncStatus).HasConversion<int>();
            builder.HasIndex("EmpresaId", nameof(Product.Sku)).IsUnique();
            builder.HasMany(x => x.Categories)
                .WithOne()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Categories).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<ProductCategory>(builder =>
        {
            builder.ToTable("ProductCategories");
            builder.HasKey(x => new { x.ProductId, x.CategoryId });
        });

        modelBuilder.Entity<ProductImage>(builder =>
        {
            builder.ToTable("ProductImages");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Conteudo).IsRequired();
            builder.Property(x => x.SyncStatus).HasConversion<int>();
            builder.HasIndex(x => x.ProductId);
            builder.HasOne<Product>()
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FormaPagamento>(builder =>
        {
            builder.ToTable("FormasPagamento");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property<Guid>("EmpresaId").IsRequired();
            builder.Property(x => x.Descricao).HasMaxLength(50).IsRequired();
            builder.Property(x => x.CorRgbBotao).HasMaxLength(7).IsRequired();
            builder.Property(x => x.CodigoTpag).HasMaxLength(2).IsRequired();
            builder.HasIndex("EmpresaId", nameof(FormaPagamento.Descricao)).IsUnique();
        });

        modelBuilder.Entity<Cliente>(builder =>
        {
            builder.ToTable("Clientes");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property<Guid>("EmpresaId").IsRequired();
            builder.Property(x => x.Nome).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Documento).HasMaxLength(14);
            builder.Property(x => x.Telefone).HasMaxLength(15);
            builder.Property(x => x.TelefoneSecundario).HasMaxLength(15);
            builder.HasIndex("EmpresaId", nameof(Cliente.Documento)).IsUnique();
        });

        modelBuilder.Entity<ClienteEndereco>(builder =>
        {
            builder.ToTable("ClientesEnderecos");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Apelido).HasMaxLength(40);
            builder.Property(x => x.Logradouro).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Numero).HasMaxLength(20).IsRequired();
            builder.Property(x => x.Complemento).HasMaxLength(60);
            builder.Property(x => x.Bairro).HasMaxLength(80).IsRequired();
            builder.Property(x => x.Cidade).HasMaxLength(80).IsRequired();
            builder.Property(x => x.Uf).HasMaxLength(2).IsRequired();
            builder.Property(x => x.Cep).HasMaxLength(8).IsRequired();
            builder.Property(x => x.Ibge).HasMaxLength(7);
            builder.HasIndex(x => x.ClienteId);
        });

        modelBuilder.Entity<Vendedor>(builder =>
        {
            builder.ToTable("Vendedores");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property<Guid>("EmpresaId").IsRequired();
            builder.Property(x => x.Nome).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Documento).HasMaxLength(14);
            builder.Property(x => x.Telefone).HasMaxLength(15);
            builder.Property(x => x.TelefoneSecundario).HasMaxLength(15);
            builder.Property(x => x.Comissao).HasPrecision(18, 2);
        });

        modelBuilder.Entity<User>(builder =>
        {
            builder.ToTable("Users");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Username).HasMaxLength(60).IsRequired();
            builder.Property(x => x.PinHash).HasMaxLength(500).IsRequired();
            builder.Property(x => x.Role).HasConversion<int>();
            builder.Property<string?>("SenhaHash").HasMaxLength(500);
            builder.Property<int>("FalhasAcesso");
            builder.Property<DateTime?>("BloqueadoAte");
            builder.Ignore(x => x.Permissoes);
            builder.HasIndex(x => x.Username).IsUnique();
        });

        modelBuilder.Entity<VinculoLoja>(builder =>
        {
            builder.ToTable("VinculosLoja");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Papel).HasConversion<int>();
            builder.HasIndex(x => new { x.UsuarioId, x.LojaId }).IsUnique();
        });

        modelBuilder.Entity<PedidoCanal>(builder =>
        {
            builder.ToTable("PedidosCanal");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.IdExterno).HasMaxLength(80).IsRequired();
            builder.Property(x => x.Numero).HasMaxLength(40).IsRequired();
            builder.Property(x => x.WaId).HasMaxLength(20);
            builder.Property(x => x.TokenPagina).HasMaxLength(40).IsRequired();
            builder.Property(x => x.ClienteNome).HasMaxLength(120);
            builder.Property(x => x.Telefone).HasMaxLength(15);
            builder.Property(x => x.Endereco).HasMaxLength(240);
            builder.Property(x => x.Observacao).HasMaxLength(400);
            builder.Property(x => x.FormaPagamentoDescricao).HasMaxLength(80);
            builder.Property(x => x.ReferenciaPix).HasMaxLength(40);
            builder.Property(x => x.PayloadPix).HasMaxLength(500);
            builder.Property(x => x.Subtotal).HasPrecision(18, 2);
            builder.Property(x => x.Desconto).HasPrecision(18, 2);
            builder.Property(x => x.Acrescimo).HasPrecision(18, 2);
            builder.Property(x => x.Total).HasPrecision(18, 2);
            builder.HasIndex(x => new { x.LojaId, x.IdExterno }).IsUnique();
            builder.HasMany(x => x.Itens)
                .WithOne()
                .HasForeignKey(x => x.PedidoId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ItemPedidoCanal>(builder =>
        {
            builder.ToTable("ItensPedidoCanal");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.ProductName).HasMaxLength(120).IsRequired();
            builder.Property(x => x.ProductSku).HasMaxLength(40).IsRequired();
            builder.Property(x => x.Quantity).HasPrecision(18, 3);
            builder.Property(x => x.UnitPrice).HasPrecision(18, 2);
            builder.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            builder.Property(x => x.Observacao).HasMaxLength(240);
        });

        modelBuilder.Entity<MensagemWhatsApp>(builder =>
        {
            builder.ToTable("MensagensWhatsApp");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.MessageId).HasMaxLength(200).IsRequired();
            builder.Property(x => x.WaId).HasMaxLength(20).IsRequired();
            builder.HasIndex(x => x.MessageId).IsUnique();
        });

        modelBuilder.Entity<SessaoWhatsApp>(builder =>
        {
            builder.ToTable("SessoesWhatsApp");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.WaId).HasMaxLength(20).IsRequired();
            builder.Property(x => x.Estado).HasMaxLength(40).IsRequired();
            builder.Property(x => x.TokenLink).HasMaxLength(40).IsRequired();
            builder.HasIndex(x => new { x.LojaId, x.WaId }).IsUnique();
        });

        modelBuilder.Entity<NumeroWhatsApp>(builder =>
        {
            builder.ToTable("NumerosWhatsApp");
            builder.HasKey(x => x.PhoneNumberId);
            builder.Property(x => x.PhoneNumberId).HasMaxLength(40);
            builder.Property(x => x.DisplayNumber).HasMaxLength(20);
        });

        modelBuilder.Entity<CashbackPrograma>(builder =>
        {
            builder.ToTable("CashbackProgramas");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Nome).HasMaxLength(80).IsRequired();
            builder.Property(x => x.Descricao).HasMaxLength(240);
            builder.Property(x => x.TratamentoFiscal).HasConversion<int>();
            builder.HasIndex(x => x.EmpresaId).IsUnique();
        });

        modelBuilder.Entity<CashbackRegra>(builder =>
        {
            builder.ToTable("CashbackRegras");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Nome).HasMaxLength(80).IsRequired();
            builder.Property(x => x.Percentual).HasPrecision(18, 2);
            builder.Property(x => x.ValorMinimoCompra).HasPrecision(18, 2);
            builder.Property(x => x.TetoPorVenda).HasPrecision(18, 2);
            builder.Property(x => x.PercentualMaximoResgate).HasPrecision(18, 2);
            builder.Property(x => x.ValorMinimoResgate).HasPrecision(18, 2);
            builder.HasIndex(x => x.ProgramaId);
        });

        modelBuilder.Entity<CashbackCarteira>(builder =>
        {
            builder.ToTable("CashbackCarteiras");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Pendente).HasPrecision(18, 2);
            builder.Property(x => x.Disponivel).HasPrecision(18, 2);
            builder.Property(x => x.Reservado).HasPrecision(18, 2);
            builder.Property(x => x.Devedor).HasPrecision(18, 2);
            builder.HasIndex(x => new { x.EmpresaId, x.ClienteId }).IsUnique();
        });

        modelBuilder.Entity<CashbackCredito>(builder =>
        {
            builder.ToTable("CashbackCreditos");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.ValorOriginal).HasPrecision(18, 2);
            builder.Property(x => x.SaldoLivre).HasPrecision(18, 2);
            builder.Property(x => x.Reservado).HasPrecision(18, 2);
            builder.Property(x => x.Consumido).HasPrecision(18, 2);
            builder.Property(x => x.Estornado).HasPrecision(18, 2);
            builder.Property(x => x.Expirado).HasPrecision(18, 2);
            builder.Property(x => x.Percentual).HasPrecision(18, 2);
            builder.Property(x => x.BaseElegivel).HasPrecision(18, 2);
            builder.Property(x => x.AguardandoLiberacao);
            builder.HasIndex(x => x.VendaId).IsUnique();
            builder.HasIndex(x => x.CarteiraId);
        });

        modelBuilder.Entity<CashbackLancamento>(builder =>
        {
            builder.ToTable("CashbackLancamentos");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Tipo).HasConversion<int>();
            builder.Property(x => x.Valor).HasPrecision(18, 2);
            builder.Property(x => x.ChaveIdempotencia).HasMaxLength(80).IsRequired();
            builder.Property(x => x.Origem).HasMaxLength(20).IsRequired();
            builder.Property(x => x.Motivo).HasMaxLength(240);
            builder.HasIndex(x => x.ChaveIdempotencia).IsUnique();
            builder.HasIndex(x => x.CarteiraId);
            builder.HasIndex(x => x.VendaId);
        });

        modelBuilder.Entity<CashbackReserva>(builder =>
        {
            builder.ToTable("CashbackReservas");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Valor).HasPrecision(18, 2);
            builder.Property(x => x.TratamentoFiscal).HasConversion<int>();
            builder.Property(x => x.Status).HasConversion<int>();
            builder.Property(x => x.ChaveIdempotencia).HasMaxLength(80).IsRequired();
            builder.HasIndex(x => x.ChaveIdempotencia).IsUnique();
            builder.HasIndex(x => x.VendaId);
        });

        modelBuilder.Entity<CashbackAlocacao>(builder =>
        {
            builder.ToTable("CashbackAlocacoes");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Valor).HasPrecision(18, 2);
            builder.HasIndex(x => new { x.ReservaId, x.CreditoId }).IsUnique();
        });

        modelBuilder.Entity<CashbackPendencia>(builder =>
        {
            builder.ToTable("CashbackPendencias");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Motivo).HasMaxLength(240).IsRequired();
            builder.HasIndex(x => x.VendaId).IsUnique();
        });

        modelBuilder.Entity<CashbackDivergencia>(builder =>
        {
            builder.ToTable("CashbackDivergencias");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Valor).HasPrecision(18, 2);
            builder.Property(x => x.Coberto).HasPrecision(18, 2);
            builder.Property(x => x.Descoberto).HasPrecision(18, 2);
            builder.HasIndex(x => x.VendaId).IsUnique();
        });

        modelBuilder.Entity<Fornecedor>(builder =>
        {
            builder.ToTable("Fornecedores");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Cnpj).HasMaxLength(14).IsRequired();
            builder.Property(x => x.Nome).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Fantasia).HasMaxLength(120);
            builder.Property(x => x.InscricaoEstadual).HasMaxLength(20);
            builder.Property(x => x.Endereco).HasMaxLength(160);
            builder.Property(x => x.Bairro).HasMaxLength(80);
            builder.Property(x => x.Municipio).HasMaxLength(80);
            builder.Property(x => x.Uf).HasMaxLength(2);
            builder.Property(x => x.Cep).HasMaxLength(8);
            builder.Property(x => x.Telefone).HasMaxLength(14);
            builder.HasIndex(x => new { x.EmpresaId, x.Cnpj }).IsUnique().HasDatabaseName("IX_Fornecedores_EmpresaId_Cnpj");
        });

        modelBuilder.Entity<VinculoProdutoFornecedor>(builder =>
        {
            builder.ToTable("VinculosProdutoFornecedor");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.CodigoFornecedor).HasMaxLength(60).IsRequired();
            builder.HasIndex(x => new { x.FornecedorId, x.CodigoFornecedor }).IsUnique().HasDatabaseName("IX_VinculosProdutoFornecedor_Fornecedor_Codigo");
            builder.HasIndex(x => x.ProductId);
        });

        modelBuilder.Entity<EntradaNFe>(builder =>
        {
            builder.ToTable("EntradasNFe");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Chave).HasMaxLength(44).IsRequired();
            builder.Property(x => x.ChaveAtiva).HasMaxLength(44);
            builder.Property(x => x.Numero).HasMaxLength(9).IsRequired();
            builder.Property(x => x.Serie).HasMaxLength(3).IsRequired();
            builder.Property(x => x.Total).HasPrecision(18, 2);
            builder.Property(x => x.Situacao).HasConversion<int>();
            builder.HasIndex(x => x.ChaveAtiva).IsUnique().HasDatabaseName("IX_EntradasNFe_ChaveAtiva");
            builder.HasIndex(x => new { x.LojaId, x.Chave });
            builder.HasMany(x => x.Itens)
                .WithOne()
                .HasForeignKey(x => x.EntradaId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<ItemEntradaNFe>(builder =>
        {
            builder.ToTable("ItensEntradaNFe");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.CodigoFornecedor).HasMaxLength(60).IsRequired();
            builder.Property(x => x.Descricao).HasMaxLength(120).IsRequired();
            builder.Property(x => x.Quantidade).HasPrecision(18, 3);
            builder.Property(x => x.CustoUnitario).HasPrecision(18, 2);
            builder.Property(x => x.PrecoAnterior).HasPrecision(18, 2);
            builder.Property(x => x.CustoAnterior).HasPrecision(18, 2);
            builder.HasIndex(x => x.EntradaId);
            builder.HasIndex(x => x.ProductId);
        });

        modelBuilder.Entity<CodigoCrt>(builder =>
        {
            builder.ToTable("CodigosCrt");
            builder.HasKey(x => x.Codigo);
            builder.Property(x => x.Descricao).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<SituacaoTributaria>(builder =>
        {
            builder.ToTable("SituacoesTributarias");
            builder.HasKey(x => new { x.Tipo, x.Codigo, x.Crt });
            builder.Property(x => x.Tipo).HasMaxLength(10).IsRequired();
            builder.Property(x => x.Codigo).HasMaxLength(3).IsRequired();
            builder.Property(x => x.Descricao).HasMaxLength(120).IsRequired();
        });

        modelBuilder.Entity<ModeloEtiqueta>(builder =>
        {
            builder.ToTable("ModelosEtiqueta");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Nome).HasMaxLength(60).IsRequired();
            builder.Property(x => x.EspacoEntreColunasMm).HasPrecision(8, 1);
            builder.Property(x => x.EspacoEntreLinhasMm).HasPrecision(8, 1);
            builder.Property(x => x.PosicaoNoPapel).HasConversion<int>();
            builder.HasIndex(x => x.LojaId);
            builder.HasMany(x => x.Elementos)
                .WithOne()
                .HasForeignKey(x => x.ModeloId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(x => x.Elementos).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<ElementoEtiqueta>(builder =>
        {
            builder.ToTable("ElementosEtiqueta");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Propriedade).HasConversion<int>();
            builder.Property(x => x.Horizontal).HasConversion<int>();
            builder.Property(x => x.Vertical).HasConversion<int>();
            builder.Property(x => x.Xmm).HasPrecision(8, 1);
            builder.Property(x => x.Ymm).HasPrecision(8, 1);
            builder.Property(x => x.LarguraMm).HasPrecision(8, 1);
            builder.Property(x => x.AlturaMm).HasPrecision(8, 1);
            builder.HasIndex(x => new { x.ModeloId, x.Propriedade }).IsUnique();
        });

        modelBuilder.Entity<SequenciaNFe55>(builder =>
        {
            builder.ToTable("SequenciasNFe55");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.CnpjEmitente).HasMaxLength(14).IsRequired();
            builder.Property(x => x.Ambiente).HasConversion<int>();
            builder.HasIndex(x => new { x.EmpresaId, x.CnpjEmitente, x.Serie, x.Ambiente }).IsUnique();
        });

        modelBuilder.Entity<EmissaoNFe55>(builder =>
        {
            builder.ToTable("EmissoesNFe55");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.CnpjEmitente).HasMaxLength(14).IsRequired();
            builder.Property(x => x.Ambiente).HasConversion<int>();
            builder.Property(x => x.Estado).HasConversion<int>();
            builder.Property(x => x.Cnf).HasMaxLength(8);
            builder.Property(x => x.Chave).HasMaxLength(44);
            builder.Property(x => x.DhEmiTexto).HasMaxLength(25);
            builder.Property(x => x.HashComando).HasMaxLength(64);
            builder.HasIndex(x => x.EmpresaId);
            builder.HasIndex(x => new { x.CnpjEmitente, x.Serie, x.Numero, x.Ambiente }).IsUnique();
        });

        modelBuilder.Entity<TentativaEmissaoNFe55>(builder =>
        {
            builder.ToTable("TentativasEmissaoNFe55");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.CnpjEmitente).HasMaxLength(14).IsRequired();
            builder.Property(x => x.Ambiente).HasConversion<int>();
            builder.Property(x => x.Situacao).HasConversion<int>();
            builder.Property(x => x.PosseId).HasMaxLength(80);
            builder.HasIndex(x => new { x.EmissaoId, x.Ordem }).IsUnique();
            builder.HasIndex(x => new { x.CnpjEmitente, x.Serie, x.Numero, x.Ambiente }).IsUnique();
            builder.HasOne<EmissaoNFe55>().WithMany().HasForeignKey(x => x.EmissaoId);
            builder.Property(x => x.HashXmlAssinado).HasMaxLength(64);
            builder.Property(x => x.CStat).HasMaxLength(4);
            builder.Property(x => x.NProt).HasMaxLength(17);
            builder.Property(x => x.NRec).HasMaxLength(15);
        });

        modelBuilder.Entity<CertificadoNFe55>(builder =>
        {
            builder.ToTable("CertificadosNFe55");
            builder.Property(x => x.Id).ValueGeneratedNever();
            builder.Property(x => x.Cnpj).HasMaxLength(14).IsRequired();
            builder.HasIndex(x => new { x.EmpresaId, x.Cnpj }).IsUnique();
        });
    }
}
