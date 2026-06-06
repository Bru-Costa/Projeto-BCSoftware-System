// ============================================================
// BCSoftware.Estoque.Infrastructure — CORRIGIDO v1.1
// BUG#7 FIX: HasComputedColumnSql para colunas GENERATED AS
// BUG#8 FIX: appsettings entregue como arquivo separado
// ============================================================

// ─── Data/EstoqueDbContext.cs ────────────────────────────────
namespace BCSoftware.Estoque.Infrastructure.Data;

public class EstoqueDbContext : DbContext, IEstoqueDbContext
{
    public EstoqueDbContext(DbContextOptions<EstoqueDbContext> options) : base(options) { }

    public DbSet<Produto> Produtos      => Set<Produto>();
    public DbSet<EstoqueItem> Estoque   => Set<EstoqueItem>();
    public DbSet<Movimentacao> Movimentacoes => Set<Movimentacao>();
    public DbSet<Categoria> Categorias  => Set<Categoria>();
    public DbSet<Marca> Marcas          => Set<Marca>();
    public DbSet<Fornecedor> Fornecedores => Set<Fornecedor>();
    public DbSet<Inventario> Inventarios  => Set<Inventario>();
    public DbSet<InventarioItem> InventarioItens => Set<InventarioItem>();
    public DbSet<NotaFiscal> NotasFiscais => Set<NotaFiscal>();
    public DbSet<NotaFiscalItem> NotaFiscalItens => Set<NotaFiscalItem>();
    public DbSet<ConfiguracaoCampo> ConfiguracoesCampos => Set<ConfiguracaoCampo>();
    public DbSet<Auditoria> Auditorias  => Set<Auditoria>();
    public DbSet<Usuario> Usuarios      => Set<Usuario>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<LocalEstoque> LocaisEstoque => Set<LocalEstoque>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("estoque");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EstoqueDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var agora = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            if (entry.Entity is BaseEntity be)
            {
                if (entry.State == EntityState.Added) be.CriadoEm = agora;
                be.AtualizadoEm = agora;
            }
        }
        return await base.SaveChangesAsync(ct);
    }
}

// ─── Configurations/ProdutoConfiguration.cs ─────────────────
public class ProdutoConfiguration : IEntityTypeConfiguration<Produto>
{
    public void Configure(EntityTypeBuilder<Produto> builder)
    {
        builder.ToTable("produtos", "estoque");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("id");
        builder.Property(p => p.CodigoInterno).HasColumnName("codigo_interno").HasMaxLength(50).IsRequired();
        builder.Property(p => p.CodigoBarras).HasColumnName("codigo_barras").HasMaxLength(50);
        builder.Property(p => p.Sku).HasColumnName("sku").HasMaxLength(100);
        builder.Property(p => p.Ean).HasColumnName("ean").HasMaxLength(20);
        builder.Property(p => p.Nome).HasColumnName("nome").HasMaxLength(500).IsRequired();
        builder.Property(p => p.Descricao).HasColumnName("descricao");
        builder.Property(p => p.UnidadeMedida).HasColumnName("unidade_medida").HasMaxLength(20).HasDefaultValue("UN");
        builder.Property(p => p.EstoqueMinimo).HasColumnName("estoque_minimo").HasPrecision(15, 4);
        builder.Property(p => p.EstoqueMaximo).HasColumnName("estoque_maximo").HasPrecision(15, 4);
        builder.Property(p => p.LocalizacaoFisica).HasColumnName("localizacao_fisica").HasMaxLength(200);
        builder.Property(p => p.ImagemUrl).HasColumnName("imagem_url").HasMaxLength(500);
        builder.Property(p => p.Ativo).HasColumnName("ativo").HasDefaultValue(true);
        builder.Property(p => p.DataValidade).HasColumnName("data_validade");
        builder.Property(p => p.DataFabricacao).HasColumnName("data_fabricacao");
        builder.Property(p => p.Lote).HasColumnName("lote").HasMaxLength(100);
        builder.Property(p => p.CategoriaId).HasColumnName("categoria_id");
        builder.Property(p => p.SubcategoriaId).HasColumnName("subcategoria_id");
        builder.Property(p => p.MarcaId).HasColumnName("marca_id");
        builder.Property(p => p.FornecedorId).HasColumnName("fornecedor_id");
        builder.Property(p => p.Referencia).HasColumnName("referencia").HasMaxLength(100);
        builder.Property(p => p.CriadoPor).HasColumnName("criado_por");
        builder.Property(p => p.CriadoEm).HasColumnName("criado_em");
        builder.Property(p => p.AtualizadoEm).HasColumnName("atualizado_em");
        builder.Property(p => p.ClassificacaoABC).HasColumnName("classificacao_abc")
            .HasConversion<string>().HasMaxLength(1);

        // Value Object: Preco
        builder.OwnsOne(p => p.Preco, preco =>
        {
            preco.Property(x => x.ValorCompra).HasColumnName("valor_compra").HasPrecision(15, 4);
            preco.Property(x => x.ValorVenda).HasColumnName("valor_venda").HasPrecision(15, 4);
            // BUG#7 FIX — Margem e Markup são propriedades calculadas C# → ignorar no banco
            preco.Ignore(x => x.Margem);
            preco.Ignore(x => x.Markup);
        });

        // Value Object: Tributacao
        builder.OwnsOne(p => p.Tributacao, t =>
        {
            t.Property(x => x.IvaPercent).HasColumnName("iva_percent").HasPrecision(5, 2).HasDefaultValue(0);
            t.Property(x => x.IcmsPercent).HasColumnName("icms_percent").HasPrecision(5, 2).HasDefaultValue(0);
            t.Property(x => x.IpiPercent).HasColumnName("ipi_percent").HasPrecision(5, 2).HasDefaultValue(0);
            t.Property(x => x.PisPercent).HasColumnName("pis_percent").HasPrecision(5, 2).HasDefaultValue(0);
            t.Property(x => x.CofinsPercent).HasColumnName("cofins_percent").HasPrecision(5, 2).HasDefaultValue(0);
            t.Property(x => x.Ncm).HasColumnName("ncm").HasMaxLength(10);
            t.Property(x => x.Cst).HasColumnName("cst").HasMaxLength(5);
            t.Property(x => x.Cfop).HasColumnName("cfop").HasMaxLength(5);
        });

        // Value Object: Dimensoes (nullable)
        builder.OwnsOne(p => p.Dimensoes, d =>
        {
            d.Property(x => x.PesoKg).HasColumnName("peso_kg").HasPrecision(10, 4);
            d.Property(x => x.AlturaCm).HasColumnName("altura_cm").HasPrecision(10, 4);
            d.Property(x => x.LarguraCm).HasColumnName("largura_cm").HasPrecision(10, 4);
            d.Property(x => x.ComprimentoCm).HasColumnName("comprimento_cm").HasPrecision(10, 4);
            d.Property(x => x.VolumeMl).HasColumnName("volume_ml").HasPrecision(10, 4);
        });

        builder.HasOne(p => p.Categoria).WithMany()
            .HasForeignKey(p => p.CategoriaId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.CodigoInterno).IsUnique();
        builder.HasIndex(p => p.Sku).IsUnique().HasFilter("sku IS NOT NULL");
        builder.HasIndex(p => p.CodigoBarras);
        builder.HasIndex(p => p.Ativo);
        builder.HasIndex(p => p.DataValidade).HasFilter("data_validade IS NOT NULL");
    }
}

public class EstoqueItemConfiguration : IEntityTypeConfiguration<EstoqueItem>
{
    public void Configure(EntityTypeBuilder<EstoqueItem> builder)
    {
        builder.ToTable("estoque", "estoque");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
        builder.Property(e => e.ProdutoId).HasColumnName("produto_id").IsRequired();
        builder.Property(e => e.QuantidadeAtual).HasColumnName("quantidade_atual").HasPrecision(15, 4);
        builder.Property(e => e.QuantidadeReservada).HasColumnName("quantidade_reservada").HasPrecision(15, 4).HasDefaultValue(0);
        builder.Property(e => e.CustoMedio).HasColumnName("custo_medio").HasPrecision(15, 4);
        builder.Property(e => e.UltimaEntrada).HasColumnName("ultima_entrada");
        builder.Property(e => e.UltimaSaida).HasColumnName("ultima_saida");
        builder.Property(e => e.CriadoEm).HasColumnName("criado_em");
        builder.Property(e => e.AtualizadoEm).HasColumnName("atualizado_em");

        // BUG#7 FIX — ValorTotalEstoque é propriedade calculada C# → não mapear para coluna
        builder.Ignore(e => e.ValorTotalEstoque);
        builder.Ignore(e => e.QuantidadeDisponivel);

        builder.HasOne(e => e.Produto).WithOne()
            .HasForeignKey<EstoqueItem>(e => e.ProdutoId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.ProdutoId).IsUnique();
    }
}

public class MovimentacaoConfiguration : IEntityTypeConfiguration<Movimentacao>
{
    public void Configure(EntityTypeBuilder<Movimentacao> builder)
    {
        builder.ToTable("movimentacoes", "estoque");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Tipo).HasColumnName("tipo")
            .HasConversion<string>().HasMaxLength(30);
        builder.Property(m => m.Quantidade).HasColumnName("quantidade").HasPrecision(15, 4);
        builder.Property(m => m.CustoUnitario).HasColumnName("custo_unitario").HasPrecision(15, 4);
        builder.Property(m => m.SaldoAnterior).HasColumnName("saldo_anterior").HasPrecision(15, 4);
        builder.Property(m => m.SaldoPosterior).HasColumnName("saldo_posterior").HasPrecision(15, 4);
        builder.Property(m => m.CustoMedioAnterior).HasColumnName("custo_medio_anterior").HasPrecision(15, 4);
        builder.Property(m => m.CustoMedioPosterior).HasColumnName("custo_medio_posterior").HasPrecision(15, 4);
        builder.Property(m => m.Lote).HasColumnName("lote").HasMaxLength(100);
        builder.Property(m => m.DataValidade).HasColumnName("data_validade");
        builder.Property(m => m.Motivo).HasColumnName("motivo");
        builder.Property(m => m.DocumentoRef).HasColumnName("documento_ref").HasMaxLength(200);
        builder.Property(m => m.NotaFiscalId).HasColumnName("nota_fiscal_id");
        builder.Property(m => m.LocalOrigemId).HasColumnName("local_origem_id");
        builder.Property(m => m.LocalDestinoId).HasColumnName("local_destino_id");
        builder.Property(m => m.UsuarioId).HasColumnName("usuario_id");
        builder.Property(m => m.CriadoEm).HasColumnName("criado_em");
        builder.Property(m => m.AtualizadoEm).HasColumnName("atualizado_em");

        // BUG#7 FIX — ValorTotal é propriedade calculada C# (=> Quantidade * CustoUnitario)
        builder.Ignore(m => m.ValorTotal);

        builder.HasOne(m => m.Produto).WithMany(p => p.Movimentacoes)
            .HasForeignKey(m => m.ProdutoId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(m => m.ProdutoId);
        builder.HasIndex(m => m.CriadoEm);
        builder.HasIndex(m => new { m.ProdutoId, m.CriadoEm });
        builder.HasIndex(m => m.Tipo);
    }
}


// ─── Repositories/BaseRepository.cs ─────────────────────────
namespace BCSoftware.Estoque.Infrastructure.Repositories;

public class BaseRepository<T, TKey> : IRepository<T, TKey> where T : class
{
    protected readonly EstoqueDbContext _context;
    protected readonly DbSet<T> _dbSet;

    public BaseRepository(EstoqueDbContext context)
    { _context = context; _dbSet = context.Set<T>(); }

    public virtual async Task<T?> GetByIdAsync(TKey id, CancellationToken ct = default)
        => await _dbSet.FindAsync(new object[] { id! }, ct);

    public virtual async Task<IEnumerable<T>> GetAllAsync(CancellationToken ct = default)
        => await _dbSet.ToListAsync(ct);

    public virtual async Task AddAsync(T entity, CancellationToken ct = default)
        => await _dbSet.AddAsync(entity, ct);

    public virtual void Update(T entity)
        => _dbSet.Update(entity);

    public virtual void Remove(T entity)
        => _dbSet.Remove(entity);

    public virtual async Task<bool> ExistsAsync(
        Expression<Func<T, bool>> predicate, CancellationToken ct = default)
        => await _dbSet.AnyAsync(predicate, ct);

    public virtual async Task<int> CountAsync(
        Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default)
        => predicate is null
            ? await _dbSet.CountAsync(ct)
            : await _dbSet.CountAsync(predicate, ct);
}

public class ProdutoRepository : BaseRepository<Produto, Guid>, IProdutoRepository
{
    public ProdutoRepository(EstoqueDbContext context) : base(context) { }

    public async Task<PagedResult<Produto>> ListarPaginadoAsync(
        int pagina, int tamanho, string? busca, int? categoriaId,
        bool? ativo, string? statusEstoque, string ordenarPor, string direcao,
        CancellationToken ct)
    {
        var query = _dbSet.Include(p => p.Categoria).AsQueryable();

        if (!string.IsNullOrWhiteSpace(busca))
        {
            var b = busca.ToLower().Trim();
            query = query.Where(p =>
                p.Nome.ToLower().Contains(b) ||
                p.CodigoInterno.ToLower().Contains(b) ||
                (p.CodigoBarras != null && p.CodigoBarras.Contains(b)) ||
                (p.Sku != null && p.Sku.ToLower().Contains(b)) ||
                (p.Ean != null && p.Ean.Contains(b)));
        }

        if (categoriaId.HasValue)
            query = query.Where(p => p.CategoriaId == categoriaId);
        if (ativo.HasValue)
            query = query.Where(p => p.Ativo == ativo);

        query = (ordenarPor.ToLower(), direcao.ToLower()) switch
        {
            ("codigo", "asc")  => query.OrderBy(p => p.CodigoInterno),
            ("codigo", "desc") => query.OrderByDescending(p => p.CodigoInterno),
            ("nome", "desc")   => query.OrderByDescending(p => p.Nome),
            ("criado_em", _)   => query.OrderByDescending(p => p.CriadoEm),
            _                  => query.OrderBy(p => p.Nome)
        };

        var total = await query.CountAsync(ct);
        var items = await query.Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(ct);
        return new PagedResult<Produto>(items, total, pagina, tamanho);
    }

    public async Task<bool> ExistePorCodigoInternoAsync(string codigo, CancellationToken ct)
        => await _dbSet.AnyAsync(p => p.CodigoInterno == codigo.ToUpper(), ct);

    public async Task<bool> ExistePorCodigoBarrasAsync(string codigo, CancellationToken ct)
        => await _dbSet.AnyAsync(p => p.CodigoBarras == codigo, ct);

    public async Task<Produto?> BuscarPorCodigoBarrasAsync(string codigo, CancellationToken ct)
        => await _dbSet.Include(p => p.Categoria)
            .FirstOrDefaultAsync(p =>
                p.CodigoBarras == codigo || p.Ean == codigo || p.Sku == codigo, ct);
}

public class EstoqueRepository : BaseRepository<EstoqueItem, int>, IEstoqueRepository
{
    public EstoqueRepository(EstoqueDbContext context) : base(context) { }

    public async Task<EstoqueItem?> GetByProdutoIdAsync(Guid produtoId, CancellationToken ct)
        => await _dbSet.Include(e => e.Produto)
            .FirstOrDefaultAsync(e => e.ProdutoId == produtoId, ct);
}

public class MovimentacaoRepository : BaseRepository<Movimentacao, Guid>, IMovimentacaoRepository
{
    public MovimentacaoRepository(EstoqueDbContext context) : base(context) { }

    public async Task<PagedResult<Movimentacao>> ListarPaginadoAsync(
        Guid? produtoId, string? tipo, DateTime? de, DateTime? ate,
        int pagina, int tamanho, CancellationToken ct)
    {
        var query = _dbSet
            .Include(m => m.Produto)
            .Include(m => m.Usuario)
            .AsQueryable();

        if (produtoId.HasValue) query = query.Where(m => m.ProdutoId == produtoId);
        if (!string.IsNullOrEmpty(tipo) &&
            Enum.TryParse<TipoMovimentacao>(tipo, true, out var tipoEnum))
            query = query.Where(m => m.Tipo == tipoEnum);
        if (de.HasValue)  query = query.Where(m => m.CriadoEm >= de.Value);
        if (ate.HasValue) query = query.Where(m => m.CriadoEm <= ate.Value);

        query = query.OrderByDescending(m => m.CriadoEm);

        var total = await query.CountAsync(ct);
        var items = await query.Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(ct);
        return new PagedResult<Movimentacao>(items, total, pagina, tamanho);
    }
}

public class RefreshTokenRepository
    : BaseRepository<RefreshToken, Guid>, IRefreshTokenRepository
{
    public RefreshTokenRepository(EstoqueDbContext context) : base(context) { }

    public async Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken ct)
        => await _dbSet.Include(r => r.Usuario)
            .FirstOrDefaultAsync(r => r.Token == token && !r.Revogado, ct);
}


// ─── UnitOfWork.cs ───────────────────────────────────────────
public class UnitOfWork : IUnitOfWork
{
    private readonly EstoqueDbContext _context;
    private IDbContextTransaction? _transaction;

    public UnitOfWork(EstoqueDbContext context) => _context = context;

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
        => await _context.SaveChangesAsync(ct);

    public async Task BeginTransactionAsync(CancellationToken ct = default)
        => _transaction = await _context.Database.BeginTransactionAsync(ct);

    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
        {
            await _transaction.CommitAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
        {
            await _transaction.RollbackAsync(ct);
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }
}


// ─── Services/JwtService.cs ──────────────────────────────────
namespace BCSoftware.Estoque.Infrastructure.Services;

public class JwtService : IJwtService
{
    private readonly IConfiguration _config;
    private readonly IRefreshTokenRepository _refreshRepo;
    private readonly IUnitOfWork _uow;

    public JwtService(IConfiguration config,
        IRefreshTokenRepository refreshRepo, IUnitOfWork uow)
    { _config = config; _refreshRepo = refreshRepo; _uow = uow; }

    public string GenerateAccessToken(Usuario usuario)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new Claim(ClaimTypes.Email,           usuario.Email),
            new Claim(ClaimTypes.Name,            usuario.Nome),
            new Claim(ClaimTypes.Role,            usuario.Perfil),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var key   = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_config["Jwt:Secret"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var exp   = DateTime.UtcNow.AddMinutes(
            int.Parse(_config["Jwt:ExpiryMinutes"] ?? "60"));

        var token = new JwtSecurityToken(
            issuer:             _config["Jwt:Issuer"],
            audience:           _config["Jwt:Audience"],
            claims:             claims,
            expires:            exp,
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<RefreshToken> GenerateRefreshTokenAsync(
        Guid usuarioId, CancellationToken ct)
    {
        var token = new RefreshToken
        {
            Id        = Guid.NewGuid(),
            UsuarioId = usuarioId,
            Token     = Convert.ToBase64String(
                System.Security.Cryptography.RandomNumberGenerator.GetBytes(64)),
            ExpiraEm  = DateTime.UtcNow.AddDays(
                int.Parse(_config["Jwt:RefreshExpiryDays"] ?? "7")),
            CriadoEm  = DateTime.UtcNow,
            AtualizadoEm = DateTime.UtcNow
        };
        await _refreshRepo.AddAsync(token, ct);
        await _uow.SaveChangesAsync(ct);
        return token;
    }

    public async Task<bool> ValidateRefreshTokenAsync(string token, CancellationToken ct)
    {
        var rt = await _refreshRepo.GetByTokenAsync(token, ct);
        return rt is not null && !rt.Revogado && rt.ExpiraEm > DateTime.UtcNow;
    }

    public Guid? GetUserIdFromToken(string token)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            var jwt     = handler.ReadJwtToken(token);
            var sub     = jwt.Claims.FirstOrDefault(
                c => c.Type == ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(sub, out var id) ? id : null;
        }
        catch { return null; }
    }
}


// ─── DependencyInjection.cs ──────────────────────────────────
namespace BCSoftware.Estoque.Infrastructure;

public static class InfrastructureServiceExtensions
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services, IConfiguration config)
    {
        // DbContext
        services.AddDbContext<EstoqueDbContext>(opts =>
            opts.UseNpgsql(config.GetConnectionString("DefaultConnection"),
                npg => npg.MigrationsAssembly(
                    typeof(InfrastructureServiceExtensions).Assembly.FullName)));

        services.AddScoped<IEstoqueDbContext>(sp =>
            sp.GetRequiredService<EstoqueDbContext>());

        // UnitOfWork
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // Repositories
        services.AddScoped<IProdutoRepository,      ProdutoRepository>();
        services.AddScoped<IEstoqueRepository,      EstoqueRepository>();
        services.AddScoped<IMovimentacaoRepository, MovimentacaoRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

        // Services
        services.AddScoped<IJwtService,   JwtService>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddScoped<IOcrService,   OcrTesseractService>();

        // Cache (Redis)
        services.AddStackExchangeRedisCache(opts =>
            opts.Configuration = config.GetConnectionString("Redis"));
        services.AddScoped<ICacheService, RedisCacheService>();

        // CurrentUser (HTTP Context)
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        return services;
    }
}
