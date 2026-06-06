// ============================================================
// BCSoftware.Estoque.Application — VERSÃO CORRIGIDA v1.1
// FIXES: BUG#1 (Atualizar+AtualizarDimensoes), BUG#9 (ProdutoDto args)
// ============================================================

// ─── DependencyInjection.cs ──────────────────────────────────
namespace BCSoftware.Estoque.Application;

public static class ApplicationServiceExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        var assembly = typeof(ApplicationServiceExtensions).Assembly;
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
        services.AddAutoMapper(assembly);
        services.AddValidatorsFromAssembly(assembly);
        // Pipeline de validação automática
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationPipelineBehavior<,>));
        return services;
    }
}

// Pipeline de validação MediatR
public class ValidationPipelineBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public ValidationPipelineBehavior(IEnumerable<IValidator<TRequest>> validators)
        => _validators = validators;

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (!_validators.Any()) return await next();

        var ctx = new ValidationContext<TRequest>(request);
        var failures = _validators
            .Select(v => v.Validate(ctx))
            .SelectMany(r => r.Errors)
            .Where(f => f != null)
            .ToList();

        if (failures.Count != 0)
            throw new ValidationException(failures);

        return await next();
    }
}


// ─── Commands/Produtos/CriarProdutoCommand.cs ────────────────
namespace BCSoftware.Estoque.Application.Commands.Produtos;

public record CriarProdutoCommand(
    string CodigoInterno,
    string Nome,
    int CategoriaId,
    decimal ValorCompra,
    decimal ValorVenda,
    decimal EstoqueMinimo,
    string UnidadeMedida = "UN",
    string? CodigoBarras = null,
    string? Sku = null,
    string? Ean = null,
    string? Descricao = null,
    int? SubcategoriaId = null,
    int? MarcaId = null,
    Guid? FornecedorId = null,
    string? Referencia = null,
    decimal EstoqueMaximo = 0,
    decimal? PesoKg = null,
    decimal? AlturaCm = null,
    decimal? LarguraCm = null,
    decimal? ComprimentoCm = null,
    decimal? VolumeMl = null,
    string? Lote = null,
    DateTime? DataFabricacao = null,
    DateTime? DataValidade = null,
    decimal IvaPercent = 0,
    decimal IcmsPercent = 0,
    decimal IpiPercent = 0,
    decimal PisPercent = 0,
    decimal CofinsPercent = 0,
    string? Ncm = null,
    string? Cst = null,
    string? Cfop = null,
    string? LocalizacaoFisica = null,
    string? ImagemUrl = null
) : IRequest<Result<ProdutoDto>>;

public class CriarProdutoCommandHandler
    : IRequestHandler<CriarProdutoCommand, Result<ProdutoDto>>
{
    private readonly IProdutoRepository _produtoRepository;
    private readonly IEstoqueRepository _estoqueRepository;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IMapper _mapper;
    private readonly ILogger<CriarProdutoCommandHandler> _logger;

    public CriarProdutoCommandHandler(
        IProdutoRepository produtoRepository,
        IEstoqueRepository estoqueRepository,
        IUnitOfWork uow,
        ICurrentUserService currentUser,
        IMapper mapper,
        ILogger<CriarProdutoCommandHandler> logger)
    {
        _produtoRepository = produtoRepository;
        _estoqueRepository = estoqueRepository;
        _uow = uow;
        _currentUser = currentUser;
        _mapper = mapper;
        _logger = logger;
    }

    public async Task<Result<ProdutoDto>> Handle(
        CriarProdutoCommand request, CancellationToken ct)
    {
        if (await _produtoRepository.ExistePorCodigoInternoAsync(request.CodigoInterno, ct))
            return Result<ProdutoDto>.Failure($"Código interno '{request.CodigoInterno}' já está em uso.");

        if (request.CodigoBarras is not null &&
            await _produtoRepository.ExistePorCodigoBarrasAsync(request.CodigoBarras, ct))
            return Result<ProdutoDto>.Failure($"Código de barras '{request.CodigoBarras}' já cadastrado.");

        var preco = Preco.Criar(request.ValorCompra, request.ValorVenda);
        var tributacao = new TributacaoProduto(
            request.IvaPercent, request.IcmsPercent, request.IpiPercent,
            request.PisPercent, request.CofinsPercent,
            request.Ncm, request.Cst, request.Cfop);

        var produto = Produto.Criar(
            request.CodigoInterno, request.Nome, request.CategoriaId,
            preco, request.EstoqueMinimo, _currentUser.UserId,
            tributacao, request.CodigoBarras, request.Sku, request.UnidadeMedida);

        // BUG#1 FIX — usa AtualizarDimensoes() separado, não parâmetro de Atualizar()
        if (request.PesoKg.HasValue || request.AlturaCm.HasValue ||
            request.LarguraCm.HasValue || request.ComprimentoCm.HasValue ||
            request.VolumeMl.HasValue)
        {
            produto.AtualizarDimensoes(new Dimensoes(
                request.PesoKg, request.AlturaCm,
                request.LarguraCm, request.ComprimentoCm, request.VolumeMl));
        }

        // Campos opcionais via Atualizar (sem dimensoes)
        produto.Atualizar(
            produto.Nome,
            descricao: request.Descricao,
            estoqueMaximo: request.EstoqueMaximo > 0 ? request.EstoqueMaximo : null,
            localizacaoFisica: request.LocalizacaoFisica,
            dataValidade: request.DataValidade,
            dataFabricacao: request.DataFabricacao,
            lote: request.Lote,
            imagemUrl: request.ImagemUrl);

        produto.ClearDomainEvents(); // limpa os events de Atualizar (duplicados neste fluxo)

        await _produtoRepository.AddAsync(produto, ct);

        var estoqueItem = EstoqueItem.Criar(produto.Id);
        await _estoqueRepository.AddAsync(estoqueItem, ct);

        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("Produto {Codigo} criado por {UsuarioId}",
            request.CodigoInterno, _currentUser.UserId);

        return Result<ProdutoDto>.Success(_mapper.Map<ProdutoDto>(produto));
    }
}

public class CriarProdutoCommandValidator : AbstractValidator<CriarProdutoCommand>
{
    public CriarProdutoCommandValidator()
    {
        RuleFor(x => x.CodigoInterno)
            .NotEmpty().WithMessage("Código interno é obrigatório.")
            .MaximumLength(50).WithMessage("Código interno deve ter no máximo 50 caracteres.")
            .Matches(@"^[A-Za-z0-9\-_]+$").WithMessage("Código interno deve conter apenas letras, números, hífens e underscores.");

        RuleFor(x => x.Nome)
            .NotEmpty().WithMessage("Nome é obrigatório.")
            .MaximumLength(500).WithMessage("Nome deve ter no máximo 500 caracteres.");

        RuleFor(x => x.CategoriaId)
            .GreaterThan(0).WithMessage("Categoria é obrigatória.");

        RuleFor(x => x.ValorCompra)
            .GreaterThanOrEqualTo(0).WithMessage("Valor de compra não pode ser negativo.");

        RuleFor(x => x.ValorVenda)
            .GreaterThanOrEqualTo(0).WithMessage("Valor de venda não pode ser negativo.");

        RuleFor(x => x.EstoqueMinimo)
            .GreaterThanOrEqualTo(0).WithMessage("Estoque mínimo não pode ser negativo.");

        RuleFor(x => x.DataValidade)
            .GreaterThan(DateTime.Today)
            .When(x => x.DataValidade.HasValue)
            .WithMessage("Data de validade deve ser futura.");

        RuleFor(x => x.IcmsPercent).InclusiveBetween(0, 100)
            .WithMessage("ICMS deve estar entre 0 e 100.");
        RuleFor(x => x.IvaPercent).InclusiveBetween(0, 100)
            .WithMessage("IVA deve estar entre 0 e 100.");
    }
}


// ─── Commands/Produtos/EditarProdutoCommand.cs ───────────────
public record EditarProdutoCommand(
    Guid Id,
    string Nome,
    string? Descricao = null,
    decimal? ValorCompra = null,
    decimal? ValorVenda = null,
    decimal? EstoqueMinimo = null,
    decimal? EstoqueMaximo = null,
    string? LocalizacaoFisica = null,
    DateTime? DataValidade = null,
    decimal? PesoKg = null,
    decimal? AlturaCm = null,
    decimal? LarguraCm = null,
    decimal? ComprimentoCm = null,
    decimal? VolumeMl = null,
    decimal? IcmsPercent = null,
    decimal? IvaPercent = null,
    string? ImagemUrl = null
) : IRequest<Result<ProdutoDto>>;

public class EditarProdutoCommandHandler
    : IRequestHandler<EditarProdutoCommand, Result<ProdutoDto>>
{
    private readonly IProdutoRepository _repo;
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;

    public EditarProdutoCommandHandler(IProdutoRepository repo, IUnitOfWork uow, IMapper mapper)
    { _repo = repo; _uow = uow; _mapper = mapper; }

    public async Task<Result<ProdutoDto>> Handle(EditarProdutoCommand request, CancellationToken ct)
    {
        var produto = await _repo.GetByIdAsync(request.Id, ct);
        if (produto is null)
            return Result<ProdutoDto>.Failure("Produto não encontrado.");

        Preco? novoPreco = null;
        if (request.ValorCompra.HasValue || request.ValorVenda.HasValue)
        {
            novoPreco = Preco.Criar(
                request.ValorCompra ?? produto.Preco.ValorCompra,
                request.ValorVenda ?? produto.Preco.ValorVenda);
        }

        produto.Atualizar(
            request.Nome,
            descricao: request.Descricao,
            preco: novoPreco,
            estoqueMinimo: request.EstoqueMinimo,
            estoqueMaximo: request.EstoqueMaximo,
            localizacaoFisica: request.LocalizacaoFisica,
            dataValidade: request.DataValidade,
            imagemUrl: request.ImagemUrl);

        // BUG#1 FIX — dimensões via método próprio
        if (request.PesoKg.HasValue || request.AlturaCm.HasValue)
        {
            produto.AtualizarDimensoes(new Dimensoes(
                request.PesoKg, request.AlturaCm,
                request.LarguraCm, request.ComprimentoCm, request.VolumeMl));
        }

        _repo.Update(produto);
        await _uow.SaveChangesAsync(ct);

        return Result<ProdutoDto>.Success(_mapper.Map<ProdutoDto>(produto));
    }
}


// ─── Commands/Movimentacoes/RegistrarEntradaCommand.cs ───────
public record RegistrarEntradaCommand(
    Guid ProdutoId,
    decimal Quantidade,
    decimal CustoUnitario,
    string? Lote = null,
    DateTime? DataValidade = null,
    string? DocumentoRef = null,
    string? Motivo = null,
    Guid? NotaFiscalId = null,
    int? LocalDestinoId = null
) : IRequest<Result<MovimentacaoDto>>;

public class RegistrarEntradaCommandHandler
    : IRequestHandler<RegistrarEntradaCommand, Result<MovimentacaoDto>>
{
    private readonly IProdutoRepository _produtoRepo;
    private readonly IEstoqueRepository _estoqueRepo;
    private readonly IMovimentacaoRepository _movRepo;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IPublisher _publisher;
    private readonly IMapper _mapper;

    public RegistrarEntradaCommandHandler(
        IProdutoRepository produtoRepo, IEstoqueRepository estoqueRepo,
        IMovimentacaoRepository movRepo, IUnitOfWork uow,
        ICurrentUserService currentUser, IPublisher publisher, IMapper mapper)
    {
        _produtoRepo = produtoRepo; _estoqueRepo = estoqueRepo;
        _movRepo = movRepo; _uow = uow;
        _currentUser = currentUser; _publisher = publisher; _mapper = mapper;
    }

    public async Task<Result<MovimentacaoDto>> Handle(
        RegistrarEntradaCommand request, CancellationToken ct)
    {
        var produto = await _produtoRepo.GetByIdAsync(request.ProdutoId, ct);
        if (produto is null)
            return Result<MovimentacaoDto>.Failure("Produto não encontrado.");
        if (!produto.Ativo)
            return Result<MovimentacaoDto>.Failure("Produto inativo. Ative-o antes de movimentar.");

        var estoqueItem = await _estoqueRepo.GetByProdutoIdAsync(request.ProdutoId, ct)
            ?? EstoqueItem.Criar(request.ProdutoId);

        var saldoAnterior      = estoqueItem.QuantidadeAtual;
        var custoMedioAnterior = estoqueItem.CustoMedio;

        estoqueItem.Entrada(request.Quantidade, request.CustoUnitario);

        var movimentacao = Movimentacao.Registrar(
            request.ProdutoId,
            TipoMovimentacao.Entrada,
            request.Quantidade,
            request.CustoUnitario,
            saldoAnterior,
            estoqueItem.QuantidadeAtual,
            custoMedioAnterior,
            estoqueItem.CustoMedio,
            _currentUser.UserId,
            request.Motivo,
            request.DocumentoRef,
            request.Lote,
            request.DataValidade,
            request.NotaFiscalId);

        await _movRepo.AddAsync(movimentacao, ct);
        _estoqueRepo.Update(estoqueItem);
        await _uow.SaveChangesAsync(ct);

        // Publicar domain events
        foreach (var @event in movimentacao.DomainEvents)
            await _publisher.Publish(@event, ct);
        movimentacao.ClearDomainEvents();

        return Result<MovimentacaoDto>.Success(_mapper.Map<MovimentacaoDto>(movimentacao));
    }
}

public record RegistrarSaidaCommand(
    Guid ProdutoId,
    decimal Quantidade,
    string? Motivo = null,
    string? DocumentoRef = null,
    string? Lote = null
) : IRequest<Result<MovimentacaoDto>>;

public class RegistrarSaidaCommandHandler
    : IRequestHandler<RegistrarSaidaCommand, Result<MovimentacaoDto>>
{
    private readonly IProdutoRepository _produtoRepo;
    private readonly IEstoqueRepository _estoqueRepo;
    private readonly IMovimentacaoRepository _movRepo;
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly IPublisher _publisher;
    private readonly IMapper _mapper;

    public RegistrarSaidaCommandHandler(
        IProdutoRepository produtoRepo, IEstoqueRepository estoqueRepo,
        IMovimentacaoRepository movRepo, IUnitOfWork uow,
        ICurrentUserService currentUser, IPublisher publisher, IMapper mapper)
    {
        _produtoRepo = produtoRepo; _estoqueRepo = estoqueRepo;
        _movRepo = movRepo; _uow = uow;
        _currentUser = currentUser; _publisher = publisher; _mapper = mapper;
    }

    public async Task<Result<MovimentacaoDto>> Handle(
        RegistrarSaidaCommand request, CancellationToken ct)
    {
        var produto = await _produtoRepo.GetByIdAsync(request.ProdutoId, ct);
        if (produto is null)
            return Result<MovimentacaoDto>.Failure("Produto não encontrado.");
        if (!produto.Ativo)
            return Result<MovimentacaoDto>.Failure("Produto inativo.");

        var estoqueItem = await _estoqueRepo.GetByProdutoIdAsync(request.ProdutoId, ct);
        if (estoqueItem is null)
            return Result<MovimentacaoDto>.Failure("Registro de estoque não encontrado para o produto.");

        if (estoqueItem.QuantidadeAtual < request.Quantidade)
            return Result<MovimentacaoDto>.Failure(
                $"Estoque insuficiente. Disponível: {estoqueItem.QuantidadeAtual}, Solicitado: {request.Quantidade}.");

        var saldoAnterior      = estoqueItem.QuantidadeAtual;
        var custoMedioAnterior = estoqueItem.CustoMedio;

        estoqueItem.Saida(request.Quantidade);

        var movimentacao = Movimentacao.Registrar(
            request.ProdutoId, TipoMovimentacao.Saida,
            request.Quantidade, custoMedioAnterior,
            saldoAnterior, estoqueItem.QuantidadeAtual,
            custoMedioAnterior, estoqueItem.CustoMedio,
            _currentUser.UserId, request.Motivo, request.DocumentoRef,
            request.Lote);

        // Verificar alerta de estoque baixo
        if (estoqueItem.QuantidadeAtual <= produto.EstoqueMinimo && produto.EstoqueMinimo > 0)
            movimentacao.AddDomainEvent(new EstoqueBaixoEvent(
                produto.Id, produto.Nome, estoqueItem.QuantidadeAtual, produto.EstoqueMinimo));

        await _movRepo.AddAsync(movimentacao, ct);
        _estoqueRepo.Update(estoqueItem);
        await _uow.SaveChangesAsync(ct);

        foreach (var @event in movimentacao.DomainEvents)
            await _publisher.Publish(@event, ct);
        movimentacao.ClearDomainEvents();

        return Result<MovimentacaoDto>.Success(_mapper.Map<MovimentacaoDto>(movimentacao));
    }
}

public record AjustarEstoqueCommand(
    Guid ProdutoId,
    string Tipo, // "ajuste_positivo" | "ajuste_negativo"
    decimal Quantidade,
    string Motivo,
    decimal? NovoCusto = null
) : IRequest<Result<MovimentacaoDto>>;


// ─── Queries/Dashboard/ObterKPIsDashboardQuery.cs ────────────
namespace BCSoftware.Estoque.Application.Queries.Dashboard;

public record ObterKPIsDashboardQuery(
    DateTime? DataInicio = null,
    DateTime? DataFim = null,
    string Periodo = "mes"
) : IRequest<Result<DashboardKPIsDto>>;

public class ObterKPIsDashboardQueryHandler
    : IRequestHandler<ObterKPIsDashboardQuery, Result<DashboardKPIsDto>>
{
    private readonly IEstoqueDbContext _context;
    private readonly ICacheService _cache;

    public ObterKPIsDashboardQueryHandler(IEstoqueDbContext context, ICacheService cache)
    { _context = context; _cache = cache; }

    public async Task<Result<DashboardKPIsDto>> Handle(
        ObterKPIsDashboardQuery request, CancellationToken ct)
    {
        var cacheKey = $"dashboard:kpis:{request.Periodo}:{DateTime.UtcNow:yyyyMMddHH}";
        var cached = await _cache.GetAsync<DashboardKPIsDto>(cacheKey);
        if (cached is not null) return Result<DashboardKPIsDto>.Success(cached);

        var hoje      = DateTime.UtcNow.Date;
        var inicioMes = new DateTime(hoje.Year, hoje.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var totalProdutos    = await _context.Produtos.CountAsync(ct: ct);
        var produtosAtivos   = await _context.Produtos.CountAsync(p => p.Ativo, ct);
        var valorEstoque     = await _context.Estoque.SumAsync(e => (decimal?)e.ValorTotalEstoque ?? 0, ct);
        var totalUnidades    = await _context.Estoque.SumAsync(e => (decimal?)e.QuantidadeAtual ?? 0, ct);
        var semEstoque       = await _context.Estoque.CountAsync(e => e.QuantidadeAtual <= 0, ct);

        var abaixoMinimo = await (
            from p in _context.Produtos
            join e in _context.Estoque on p.Id equals e.ProdutoId
            where p.Ativo && p.EstoqueMinimo > 0 && e.QuantidadeAtual <= p.EstoqueMinimo
            select p.Id).CountAsync(ct);

        var proximosVencimento = await _context.Produtos.CountAsync(
            p => p.Ativo && p.DataValidade != null &&
                 p.DataValidade <= DateTime.UtcNow.AddDays(30), ct);

        var entradasHoje = await _context.Movimentacoes
            .Where(m => m.Tipo == TipoMovimentacao.Entrada &&
                        m.CriadoEm.Date == hoje)
            .Select(m => new { m.Quantidade, ValorTotal = m.Quantidade * m.CustoUnitario })
            .ToListAsync(ct);

        var saidasHoje = await _context.Movimentacoes
            .Where(m => m.Tipo == TipoMovimentacao.Saida &&
                        m.CriadoEm.Date == hoje)
            .Select(m => new { m.Quantidade, ValorTotal = m.Quantidade * m.CustoUnitario })
            .ToListAsync(ct);

        var entradasMes = await _context.Movimentacoes
            .Where(m => m.Tipo == TipoMovimentacao.Entrada && m.CriadoEm >= inicioMes)
            .SumAsync(m => (decimal?)m.Quantidade ?? 0, ct);

        var saidasMes = await _context.Movimentacoes
            .Where(m => m.Tipo == TipoMovimentacao.Saida && m.CriadoEm >= inicioMes)
            .SumAsync(m => (decimal?)m.Quantidade ?? 0, ct);

        var top10 = await _context.Movimentacoes
            .Where(m => m.Tipo == TipoMovimentacao.Saida &&
                        m.CriadoEm >= DateTime.UtcNow.AddMonths(-1))
            .GroupBy(m => new { m.ProdutoId })
            .Select(g => new TopProdutoDto(
                g.Key.ProdutoId,
                _context.Produtos.Where(p => p.Id == g.Key.ProdutoId).Select(p => p.Nome).FirstOrDefault() ?? "",
                g.Sum(m => m.Quantidade),
                g.Sum(m => m.Quantidade * m.CustoUnitario)))
            .OrderByDescending(x => x.Quantidade)
            .Take(10)
            .ToListAsync(ct);

        var kpis = new DashboardKPIsDto(
            TotalProdutos:           totalProdutos,
            ProdutosAtivos:          produtosAtivos,
            ProdutosInativos:        totalProdutos - produtosAtivos,
            EstoqueTotalUnidades:    totalUnidades,
            ValorFinanceiroEstoque:  valorEstoque,
            ProdutosSemEstoque:      semEstoque,
            ProdutosAbaixoMinimo:    abaixoMinimo,
            ProdutosProximosVencimento: proximosVencimento,
            EntradasQtdHoje:         entradasHoje.Sum(x => x.Quantidade),
            EntradasValorHoje:       entradasHoje.Sum(x => x.ValorTotal),
            SaidasQtdHoje:           saidasHoje.Sum(x => x.Quantidade),
            SaidasValorHoje:         saidasHoje.Sum(x => x.ValorTotal),
            EntradasQtdMes:          entradasMes,
            SaidasQtdMes:            saidasMes,
            Top10Produtos:           top10);

        await _cache.SetAsync(cacheKey, kpis, TimeSpan.FromMinutes(5));
        return Result<DashboardKPIsDto>.Success(kpis);
    }
}


// ─── DTOs ────────────────────────────────────────────────────
namespace BCSoftware.Estoque.Application.DTOs;

public record DashboardKPIsDto(
    int TotalProdutos,
    int ProdutosAtivos,
    int ProdutosInativos,
    decimal EstoqueTotalUnidades,
    decimal ValorFinanceiroEstoque,
    int ProdutosSemEstoque,
    int ProdutosAbaixoMinimo,
    int ProdutosProximosVencimento,
    decimal EntradasQtdHoje,
    decimal EntradasValorHoje,
    decimal SaidasQtdHoje,
    decimal SaidasValorHoje,
    decimal EntradasQtdMes,
    decimal SaidasQtdMes,
    List<TopProdutoDto> Top10Produtos);

public record TopProdutoDto(Guid ProdutoId, string Nome, decimal Quantidade, decimal Valor);

// BUG#9 FIX — 18 parâmetros corretos e na ordem certa
public record ProdutoDto(
    Guid Id,
    string CodigoInterno,
    string? CodigoBarras,
    string? Sku,
    string Nome,
    string? Descricao,
    string? Categoria,
    string UnidadeMedida,
    decimal ValorCompra,
    decimal ValorVenda,
    decimal Margem,
    decimal Markup,
    decimal EstoqueMinimo,
    decimal EstoqueMaximo,
    decimal? QuantidadeAtual,
    string? StatusEstoque,
    bool Ativo,
    DateTime CriadoEm);

public record ProdutoDetalhadoDto(
    Guid Id,
    string CodigoInterno,
    string? CodigoBarras,
    string? Sku,
    string? Ean,
    string Nome,
    string? Descricao,
    string? Categoria,
    string? Subcategoria,
    string? Marca,
    string UnidadeMedida,
    string? Lote,
    DateTime? DataFabricacao,
    DateTime? DataValidade,
    decimal ValorCompra,
    decimal ValorVenda,
    decimal Margem,
    decimal Markup,
    decimal EstoqueMinimo,
    decimal EstoqueMaximo,
    decimal? QuantidadeAtual,
    decimal? CustoMedio,
    decimal? ValorTotalEstoque,
    string? StatusEstoque,
    string? LocalizacaoFisica,
    string? ImagemUrl,
    TributacaoProduto? Tributacao,
    Dimensoes? Dimensoes,
    bool Ativo,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

public record MovimentacaoDto(
    Guid Id,
    Guid ProdutoId,
    string NomeProduto,
    string Tipo,
    decimal Quantidade,
    decimal CustoUnitario,
    decimal ValorTotal,
    decimal SaldoAnterior,
    decimal SaldoPosterior,
    decimal CustoMedioAnterior,
    decimal CustoMedioPosterior,
    string? Lote,
    string? Motivo,
    string? DocumentoRef,
    string NomeUsuario,
    DateTime CriadoEm);

public record EstoqueDto(
    Guid ProdutoId,
    string NomeProduto,
    string CodigoInterno,
    decimal QuantidadeAtual,
    decimal QuantidadeReservada,
    decimal QuantidadeDisponivel,
    decimal CustoMedio,
    decimal ValorTotalEstoque,
    string StatusEstoque,
    DateTime? UltimaEntrada,
    DateTime? UltimaSaida);

public record LoginResponseDto(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    string NomeUsuario,
    string Email,
    string Perfil);


// ─── Result<T> ───────────────────────────────────────────────
public class Result<T>
{
    public bool IsSuccess { get; }
    public T? Data { get; }
    public string? Error { get; }
    public List<string> Errors { get; } = new();

    private Result(bool success, T? data, string? error)
    { IsSuccess = success; Data = data; Error = error; }

    public static Result<T> Success(T data) => new(true, data, null);
    public static Result<T> Failure(string error) => new(false, default, error);
    public static Result<T> Failure(List<string> errors)
    {
        var r = new Result<T>(false, default, errors.FirstOrDefault());
        r.Errors.AddRange(errors);
        return r;
    }
}


// ─── Mappings/AutoMapperProfile.cs ───────────────────────────
namespace BCSoftware.Estoque.Application.Mappings;

public class EstoqueAutoMapperProfile : Profile
{
    public EstoqueAutoMapperProfile()
    {
        CreateMap<Produto, ProdutoDto>()
            .ForMember(d => d.Categoria,    o => o.MapFrom(s => s.Categoria != null ? s.Categoria.Nome : null))
            .ForMember(d => d.ValorCompra,  o => o.MapFrom(s => s.Preco.ValorCompra))
            .ForMember(d => d.ValorVenda,   o => o.MapFrom(s => s.Preco.ValorVenda))
            .ForMember(d => d.Margem,       o => o.MapFrom(s => s.Preco.Margem))
            .ForMember(d => d.Markup,       o => o.MapFrom(s => s.Preco.Markup))
            .ForMember(d => d.QuantidadeAtual,  o => o.Ignore())
            .ForMember(d => d.StatusEstoque,    o => o.Ignore());

        CreateMap<Produto, ProdutoDetalhadoDto>()
            .ForMember(d => d.Categoria,    o => o.MapFrom(s => s.Categoria != null ? s.Categoria.Nome : null))
            .ForMember(d => d.ValorCompra,  o => o.MapFrom(s => s.Preco.ValorCompra))
            .ForMember(d => d.ValorVenda,   o => o.MapFrom(s => s.Preco.ValorVenda))
            .ForMember(d => d.Margem,       o => o.MapFrom(s => s.Preco.Margem))
            .ForMember(d => d.Markup,       o => o.MapFrom(s => s.Preco.Markup))
            .ForMember(d => d.QuantidadeAtual,    o => o.Ignore())
            .ForMember(d => d.CustoMedio,         o => o.Ignore())
            .ForMember(d => d.ValorTotalEstoque,  o => o.Ignore())
            .ForMember(d => d.StatusEstoque,      o => o.Ignore());

        CreateMap<Movimentacao, MovimentacaoDto>()
            .ForMember(d => d.NomeProduto,  o => o.MapFrom(s => s.Produto != null ? s.Produto.Nome : ""))
            .ForMember(d => d.Tipo,         o => o.MapFrom(s => s.Tipo.ToString().ToLower()))
            .ForMember(d => d.ValorTotal,   o => o.MapFrom(s => s.ValorTotal))
            .ForMember(d => d.NomeUsuario,  o => o.MapFrom(s => s.Usuario != null ? s.Usuario.Nome : ""));

        CreateMap<EstoqueItem, EstoqueDto>()
            .ForMember(d => d.NomeProduto,   o => o.MapFrom(s => s.Produto != null ? s.Produto.Nome : ""))
            .ForMember(d => d.CodigoInterno, o => o.MapFrom(s => s.Produto != null ? s.Produto.CodigoInterno : ""))
            .ForMember(d => d.StatusEstoque, o => o.Ignore());
    }
}
