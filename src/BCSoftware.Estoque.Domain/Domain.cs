// ============================================================
// BCSoftware.Estoque.Domain — VERSÃO CORRIGIDA v1.1
// FIXES: BUG#1 Atualizar+Dimensoes, BUG#2 BaseEntity<int>,
//        BUG#3 Interfaces IDomainEvent/IRepository declaradas
// ============================================================

// ─── Common/IDomainEvent.cs ──────────────────────────────────
namespace BCSoftware.Estoque.Domain.Common;

/// <summary>Marcador para todos os Domain Events</summary>
public interface IDomainEvent
{
    DateTime OcorridoEm { get; }
}

/// <summary>Base para entidades com chave Guid</summary>
public abstract class BaseEntity
{
    public Guid Id { get; protected set; }
    public DateTime CriadoEm { get; protected set; }
    public DateTime AtualizadoEm { get; protected set; }

    private readonly List<IDomainEvent> _domainEvents = new();
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void AddDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
    public void ClearDomainEvents() => _domainEvents.Clear();
}

/// <summary>Base para entidades com chave tipada (ex: int)</summary>
public abstract class BaseEntity<TKey>
{
    public TKey Id { get; protected set; } = default!;
    public DateTime CriadoEm { get; protected set; }
    public DateTime AtualizadoEm { get; protected set; }

    private readonly List<IDomainEvent> _domainEvents = new();
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void AddDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
    public void ClearDomainEvents() => _domainEvents.Clear();
}


// ─── Common/IRepository.cs ───────────────────────────────────
namespace BCSoftware.Estoque.Domain.Interfaces.Repositories;

/// <summary>BUG#3 FIX — Contrato genérico de repositório</summary>
public interface IRepository<T, TKey> where T : class
{
    Task<T?> GetByIdAsync(TKey id, CancellationToken ct = default);
    Task<IEnumerable<T>> GetAllAsync(CancellationToken ct = default);
    Task AddAsync(T entity, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
    Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<T, bool>> predicate, CancellationToken ct = default);
    Task<int> CountAsync(System.Linq.Expressions.Expression<Func<T, bool>>? predicate = null, CancellationToken ct = default);
}

public interface IProdutoRepository : IRepository<Produto, Guid>
{
    Task<PagedResult<Produto>> ListarPaginadoAsync(
        int pagina, int tamanho, string? busca, int? categoriaId,
        bool? ativo, string? statusEstoque, string ordenarPor, string direcao,
        CancellationToken ct);
    Task<bool> ExistePorCodigoInternoAsync(string codigo, CancellationToken ct);
    Task<bool> ExistePorCodigoBarrasAsync(string codigo, CancellationToken ct);
    Task<Produto?> BuscarPorCodigoBarrasAsync(string codigo, CancellationToken ct);
}

public interface IEstoqueRepository : IRepository<EstoqueItem, int>
{
    Task<EstoqueItem?> GetByProdutoIdAsync(Guid produtoId, CancellationToken ct);
}

public interface IMovimentacaoRepository : IRepository<Movimentacao, Guid>
{
    Task<PagedResult<Movimentacao>> ListarPaginadoAsync(
        Guid? produtoId, string? tipo, DateTime? de, DateTime? ate,
        int pagina, int tamanho, CancellationToken ct);
}

public interface IRefreshTokenRepository : IRepository<RefreshToken, Guid>
{
    Task<RefreshToken?> GetByTokenAsync(string token, CancellationToken ct);
}

public interface IInventarioRepository : IRepository<Inventario, int>
{
    Task<Inventario?> GetComItensAsync(int id, CancellationToken ct);
}

/// <summary>Unit of Work — controla transações</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task BeginTransactionAsync(CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}

/// <summary>Acesso ao DbContext pela camada Application (leitura)</summary>
public interface IEstoqueDbContext
{
    Microsoft.EntityFrameworkCore.DbSet<Produto> Produtos { get; }
    Microsoft.EntityFrameworkCore.DbSet<EstoqueItem> Estoque { get; }
    Microsoft.EntityFrameworkCore.DbSet<Movimentacao> Movimentacoes { get; }
    Microsoft.EntityFrameworkCore.DbSet<Categoria> Categorias { get; }
    Microsoft.EntityFrameworkCore.DbSet<Inventario> Inventarios { get; }
    Microsoft.EntityFrameworkCore.DbSet<InventarioItem> InventarioItens { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}


// ─── Common/IServices.cs ─────────────────────────────────────
namespace BCSoftware.Estoque.Domain.Interfaces.Services;

public interface IJwtService
{
    string GenerateAccessToken(Usuario usuario);
    Task<RefreshToken> GenerateRefreshTokenAsync(Guid usuarioId, CancellationToken ct);
    Task<bool> ValidateRefreshTokenAsync(string token, CancellationToken ct);
    Guid? GetUserIdFromToken(string token);
}

public interface IEmailService
{
    Task EnviarRecuperacaoSenhaAsync(string email, string token, string nome);
    Task EnviarNotificacaoAsync(string email, string assunto, string corpo);
}

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key);
    Task SetAsync<T>(string key, T value, TimeSpan? expiry = null);
    Task RemoveAsync(string key);
    Task RemoveByPrefixAsync(string prefix);
}

public interface ICurrentUserService
{
    Guid UserId { get; }
    string Email { get; }
    string Perfil { get; }
    bool IsAuthenticated { get; }
}

public interface IOcrService
{
    Task<OcrResultado> ProcessarImagemAsync(Stream imagem, string nomeArquivo, CancellationToken ct);
}

public record OcrResultado(
    bool Sucesso,
    string? TextoExtraido,
    NotaFiscalOcrDto? DadosNota,
    string? Erro);

public record NotaFiscalOcrDto(
    string? NumeroNota,
    string? Serie,
    string? ChaveAcesso,
    string? EmitenteNome,
    string? EmitenteCnpj,
    DateTime? DataEmissao,
    decimal? ValorTotal,
    List<ItemNfOcrDto> Itens);

public record ItemNfOcrDto(
    string? Codigo,
    string? Descricao,
    decimal? Quantidade,
    string? Unidade,
    decimal? ValorUnitario,
    decimal? ValorTotal);


// ─── Entities/Produto.cs ─────────────────────────────────────
namespace BCSoftware.Estoque.Domain.Entities;

public class Produto : BaseEntity
{
    public string CodigoInterno { get; private set; } = default!;
    public string? CodigoBarras { get; private set; }
    public string? Sku { get; private set; }
    public string? Ean { get; private set; }
    public string Nome { get; private set; } = default!;
    public string? Descricao { get; private set; }
    public int? CategoriaId { get; private set; }
    public Categoria? Categoria { get; private set; }
    public int? SubcategoriaId { get; private set; }
    public int? MarcaId { get; private set; }
    public Guid? FornecedorId { get; private set; }
    public string? Referencia { get; private set; }

    // BUG#1 FIX — Dimensoes como propriedade owned (não parâmetro de Atualizar)
    public Dimensoes? Dimensoes { get; private set; }

    public string UnidadeMedida { get; private set; } = "UN";
    public string? Lote { get; private set; }
    public DateTime? DataFabricacao { get; private set; }
    public DateTime? DataValidade { get; private set; }
    public TributacaoProduto Tributacao { get; private set; } = default!;
    public Preco Preco { get; private set; } = default!;
    public decimal EstoqueMinimo { get; private set; }
    public decimal EstoqueMaximo { get; private set; }
    public string? LocalizacaoFisica { get; private set; }
    public string? ImagemUrl { get; private set; }
    public ClassificacaoABC? ClassificacaoABC { get; private set; }
    public bool Ativo { get; private set; } = true;
    public Guid? CriadoPor { get; private set; }

    private readonly List<Movimentacao> _movimentacoes = new();
    public IReadOnlyCollection<Movimentacao> Movimentacoes => _movimentacoes.AsReadOnly();

    private Produto() { }

    public static Produto Criar(
        string codigoInterno,
        string nome,
        int categoriaId,
        Preco preco,
        decimal estoqueMinimo,
        Guid criadoPor,
        TributacaoProduto? tributacao = null,
        string? codigoBarras = null,
        string? sku = null,
        string unidadeMedida = "UN")
    {
        if (string.IsNullOrWhiteSpace(codigoInterno))
            throw new DomainException("Código interno é obrigatório.");
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome do produto é obrigatório.");
        if (preco.ValorCompra < 0)
            throw new DomainException("Valor de compra não pode ser negativo.");

        var produto = new Produto
        {
            Id = Guid.NewGuid(),
            CodigoInterno = codigoInterno.Trim().ToUpper(),
            Nome = nome.Trim(),
            CategoriaId = categoriaId,
            CodigoBarras = codigoBarras,
            Sku = sku,
            UnidadeMedida = unidadeMedida,
            Preco = preco,
            EstoqueMinimo = estoqueMinimo,
            Tributacao = tributacao ?? new TributacaoProduto(),
            CriadoPor = criadoPor,
            CriadoEm = DateTime.UtcNow,
            AtualizadoEm = DateTime.UtcNow
        };

        produto.AddDomainEvent(new ProdutoCadastradoEvent(produto.Id, produto.Nome, criadoPor));
        return produto;
    }

    // BUG#1 FIX — Atualizar NÃO recebe dimensoes como parâmetro
    // Dimensoes têm método próprio: AtualizarDimensoes()
    public void Atualizar(
        string nome,
        string? descricao = null,
        Preco? preco = null,
        decimal? estoqueMinimo = null,
        decimal? estoqueMaximo = null,
        TributacaoProduto? tributacao = null,
        string? localizacaoFisica = null,
        DateTime? dataValidade = null,
        DateTime? dataFabricacao = null,
        string? lote = null,
        string? imagemUrl = null)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("Nome do produto é obrigatório.");

        Nome = nome.Trim();
        Descricao = descricao;
        if (preco != null) Preco = preco;
        if (estoqueMinimo.HasValue) EstoqueMinimo = estoqueMinimo.Value;
        if (estoqueMaximo.HasValue) EstoqueMaximo = estoqueMaximo.Value;
        if (tributacao != null) Tributacao = tributacao;
        if (localizacaoFisica != null) LocalizacaoFisica = localizacaoFisica;
        if (dataValidade.HasValue) DataValidade = dataValidade;
        if (dataFabricacao.HasValue) DataFabricacao = dataFabricacao;
        if (lote != null) Lote = lote;
        if (imagemUrl != null) ImagemUrl = imagemUrl;
        AtualizadoEm = DateTime.UtcNow;

        AddDomainEvent(new ProdutoAtualizadoEvent(Id, Nome));
    }

    // BUG#1 FIX — Método separado para dimensões
    public void AtualizarDimensoes(Dimensoes dimensoes)
    {
        Dimensoes = dimensoes;
        AtualizadoEm = DateTime.UtcNow;
    }

    public void Desativar(Guid usuarioId)
    {
        if (!Ativo) throw new DomainException("Produto já está inativo.");
        Ativo = false;
        AtualizadoEm = DateTime.UtcNow;
        AddDomainEvent(new ProdutoDesativadoEvent(Id, Nome, usuarioId));
    }

    public void Reativar()
    {
        if (Ativo) throw new DomainException("Produto já está ativo.");
        Ativo = true;
        AtualizadoEm = DateTime.UtcNow;
        AddDomainEvent(new ProdutoReativadoEvent(Id, Nome));
    }

    public void DefinirClassificacaoABC(ClassificacaoABC classificacao)
    {
        ClassificacaoABC = classificacao;
        AtualizadoEm = DateTime.UtcNow;
    }

    public bool EstaProximoDoVencimento(int diasAntecedencia = 30)
    {
        if (!DataValidade.HasValue) return false;
        return DataValidade.Value.Date <= DateTime.UtcNow.Date.AddDays(diasAntecedencia);
    }

    public bool EstaVencido() =>
        DataValidade.HasValue && DataValidade.Value.Date < DateTime.UtcNow.Date;
}


// ─── Entities/EstoqueItem.cs ─────────────────────────────────
namespace BCSoftware.Estoque.Domain.Entities;

// BUG#2 FIX — EstoqueItem herda BaseEntity<int> corretamente
// BaseEntity<int> já expõe CriadoEm/AtualizadoEm
public class EstoqueItem : BaseEntity<int>
{
    public Guid ProdutoId { get; private set; }
    public Produto? Produto { get; private set; }
    public decimal QuantidadeAtual { get; private set; }
    public decimal QuantidadeReservada { get; private set; }
    public decimal QuantidadeDisponivel => QuantidadeAtual - QuantidadeReservada;
    public decimal CustoMedio { get; private set; }
    public decimal ValorTotalEstoque => QuantidadeAtual * CustoMedio;
    public DateTime? UltimaEntrada { get; private set; }
    public DateTime? UltimaSaida { get; private set; }

    private EstoqueItem() { }

    // BUG#2 FIX — seta CriadoEm e AtualizadoEm via herança
    public static EstoqueItem Criar(Guid produtoId) => new()
    {
        ProdutoId = produtoId,
        QuantidadeAtual = 0,
        QuantidadeReservada = 0,
        CustoMedio = 0,
        CriadoEm = DateTime.UtcNow,
        AtualizadoEm = DateTime.UtcNow
    };

    public void Entrada(decimal quantidade, decimal custo)
    {
        if (quantidade <= 0)
            throw new DomainException("Quantidade de entrada deve ser positiva.");
        if (custo < 0)
            throw new DomainException("Custo unitário não pode ser negativo.");

        CustoMedio = CalcularCustoMedio(quantidade, custo);
        QuantidadeAtual += quantidade;
        UltimaEntrada = DateTime.UtcNow;
        AtualizadoEm = DateTime.UtcNow;
    }

    public void Saida(decimal quantidade, bool permitirNegativo = false)
    {
        if (quantidade <= 0)
            throw new DomainException("Quantidade de saída deve ser positiva.");
        if (!permitirNegativo && QuantidadeAtual < quantidade)
            throw new EstoqueInsuficienteException(ProdutoId, QuantidadeAtual, quantidade);

        QuantidadeAtual -= quantidade;
        UltimaSaida = DateTime.UtcNow;
        AtualizadoEm = DateTime.UtcNow;
    }

    public void Ajustar(decimal novaQuantidade, decimal? novoCusto = null)
    {
        if (novaQuantidade < 0)
            throw new DomainException("Quantidade ajustada não pode ser negativa.");

        QuantidadeAtual = novaQuantidade;
        if (novoCusto.HasValue && novoCusto.Value > 0)
            CustoMedio = novoCusto.Value;
        AtualizadoEm = DateTime.UtcNow;
    }

    public void Reservar(decimal quantidade)
    {
        if (quantidade <= 0) throw new DomainException("Quantidade a reservar deve ser positiva.");
        if (QuantidadeDisponivel < quantidade)
            throw new DomainException($"Quantidade disponível insuficiente para reserva. Disponível: {QuantidadeDisponivel}");
        QuantidadeReservada += quantidade;
        AtualizadoEm = DateTime.UtcNow;
    }

    public void LiberarReserva(decimal quantidade)
    {
        QuantidadeReservada = Math.Max(0, QuantidadeReservada - quantidade);
        AtualizadoEm = DateTime.UtcNow;
    }

    private decimal CalcularCustoMedio(decimal qtdNova, decimal custoNovo)
    {
        var totalAtual = QuantidadeAtual * CustoMedio;
        var totalNovo = qtdNova * custoNovo;
        var qtdTotal = QuantidadeAtual + qtdNova;
        return qtdTotal > 0 ? (totalAtual + totalNovo) / qtdTotal : custoNovo;
    }
}


// ─── Entities/Movimentacao.cs ────────────────────────────────
namespace BCSoftware.Estoque.Domain.Entities;

public class Movimentacao : BaseEntity
{
    public Guid ProdutoId { get; private set; }
    public Produto? Produto { get; private set; }
    public TipoMovimentacao Tipo { get; private set; }
    public decimal Quantidade { get; private set; }
    public decimal CustoUnitario { get; private set; }
    // BUG#7 FIX — ValorTotal como propriedade calculada C# (não coluna SQL gerada no EF)
    public decimal ValorTotal => Quantidade * CustoUnitario;
    public decimal SaldoAnterior { get; private set; }
    public decimal SaldoPosterior { get; private set; }
    public decimal CustoMedioAnterior { get; private set; }
    public decimal CustoMedioPosterior { get; private set; }
    public string? Lote { get; private set; }
    public DateTime? DataValidade { get; private set; }
    public string? Motivo { get; private set; }
    public string? DocumentoRef { get; private set; }
    public Guid? NotaFiscalId { get; private set; }
    public int? LocalOrigemId { get; private set; }
    public int? LocalDestinoId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public Usuario? Usuario { get; private set; }

    private Movimentacao() { }

    public static Movimentacao Registrar(
        Guid produtoId,
        TipoMovimentacao tipo,
        decimal quantidade,
        decimal custoUnitario,
        decimal saldoAnterior,
        decimal saldoPosterior,
        decimal custoMedioAnterior,
        decimal custoMedioPosterior,
        Guid usuarioId,
        string? motivo = null,
        string? documentoRef = null,
        string? lote = null,
        DateTime? dataValidade = null,
        Guid? notaFiscalId = null)
    {
        if (quantidade <= 0)
            throw new DomainException("Quantidade deve ser maior que zero.");
        if (custoUnitario < 0)
            throw new DomainException("Custo unitário não pode ser negativo.");

        var mov = new Movimentacao
        {
            Id = Guid.NewGuid(),
            ProdutoId = produtoId,
            Tipo = tipo,
            Quantidade = quantidade,
            CustoUnitario = custoUnitario,
            SaldoAnterior = saldoAnterior,
            SaldoPosterior = saldoPosterior,
            CustoMedioAnterior = custoMedioAnterior,
            CustoMedioPosterior = custoMedioPosterior,
            UsuarioId = usuarioId,
            Motivo = motivo,
            DocumentoRef = documentoRef,
            Lote = lote,
            DataValidade = dataValidade,
            NotaFiscalId = notaFiscalId,
            CriadoEm = DateTime.UtcNow,
            AtualizadoEm = DateTime.UtcNow
        };

        mov.AddDomainEvent(new MovimentacaoRegistradaEvent(produtoId, tipo, quantidade, usuarioId));
        return mov;
    }
}


// ─── Entities/Supporting ─────────────────────────────────────
namespace BCSoftware.Estoque.Domain.Entities;

public class Categoria : BaseEntity<int>
{
    public string Nome { get; set; } = default!;
    public string? Descricao { get; set; }
    public int? CategoriaPaiId { get; set; }
    public Categoria? CategoriaPai { get; set; }
    public bool Ativo { get; set; } = true;
}

public class Marca : BaseEntity<int>
{
    public string Nome { get; set; } = default!;
    public bool Ativo { get; set; } = true;
}

public class Usuario : BaseEntity
{
    public string Nome { get; set; } = default!;
    public string Email { get; set; } = default!;
    public string SenhaHash { get; set; } = default!;
    public string Perfil { get; set; } = "operador";
    public bool MfaHabilitado { get; set; }
    public string? MfaSecret { get; set; }
    public bool EmailConfirmado { get; set; }
    public bool Ativo { get; set; } = true;
    public DateTime? UltimoAcesso { get; set; }
    public int TentativasLogin { get; set; }
    public DateTime? BloqueadoAte { get; set; }

    public bool EstaBloqueado() =>
        BloqueadoAte.HasValue && BloqueadoAte.Value > DateTime.UtcNow;
}

public class RefreshToken : BaseEntity
{
    public Guid UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public string Token { get; set; } = default!;
    public DateTime ExpiraEm { get; set; }
    public bool Revogado { get; set; }
}

public class Inventario : BaseEntity<int>
{
    public string Codigo { get; set; } = default!;
    public TipoInventario Tipo { get; set; }
    public StatusInventario Status { get; set; } = StatusInventario.Pendente;
    public string? Descricao { get; set; }
    public DateTime? DataInicio { get; set; }
    public DateTime? DataFim { get; set; }
    public Guid? ResponsavelId { get; set; }
    public Guid? AprovadoPor { get; set; }
    public string? Observacoes { get; set; }
    public Guid? CriadoPor { get; set; }

    private readonly List<InventarioItem> _itens = new();
    public IReadOnlyCollection<InventarioItem> Itens => _itens.AsReadOnly();
}

public class InventarioItem : BaseEntity<int>
{
    public int InventarioId { get; set; }
    public Guid ProdutoId { get; set; }
    public Produto? Produto { get; set; }
    public decimal QuantidadeSistema { get; set; }
    public decimal? QuantidadeContada { get; set; }
    public decimal? QuantidadeRecontada { get; set; }
    public decimal QuantidadeFinal => QuantidadeRecontada ?? QuantidadeContada ?? 0;
    public decimal Divergencia => QuantidadeFinal - QuantidadeSistema;
    public decimal? ValorDivergencia { get; set; }
    public bool Ajustado { get; set; }
    public Guid? ContadoPor { get; set; }
    public Guid? RecontadoPor { get; set; }
    public DateTime? ContadoEm { get; set; }
    public DateTime? RecontadoEm { get; set; }
    public string? Observacoes { get; set; }
}


// ─── ValueObjects ────────────────────────────────────────────
namespace BCSoftware.Estoque.Domain.ValueObjects;

public record Preco
{
    public decimal ValorCompra { get; init; }
    public decimal ValorVenda { get; init; }
    public decimal Margem => ValorVenda > 0 ? (ValorVenda - ValorCompra) / ValorVenda * 100 : 0;
    public decimal Markup => ValorCompra > 0 ? (ValorVenda - ValorCompra) / ValorCompra * 100 : 0;

    private Preco() { }

    public static Preco Criar(decimal compra, decimal venda)
    {
        if (compra < 0) throw new DomainException("Valor de compra não pode ser negativo.");
        if (venda < 0) throw new DomainException("Valor de venda não pode ser negativo.");
        return new Preco { ValorCompra = compra, ValorVenda = venda };
    }
}

public record Dimensoes(
    decimal? PesoKg,
    decimal? AlturaCm,
    decimal? LarguraCm,
    decimal? ComprimentoCm,
    decimal? VolumeMl);

public record TributacaoProduto(
    decimal IvaPercent = 0,
    decimal IcmsPercent = 0,
    decimal IpiPercent = 0,
    decimal PisPercent = 0,
    decimal CofinsPercent = 0,
    string? Ncm = null,
    string? Cst = null,
    string? Cfop = null);

public record PagedResult<T>(
    List<T> Items,
    int Total,
    int Pagina,
    int TamanhoPagina)
{
    public int TotalPaginas => TamanhoPagina > 0 ? (int)Math.Ceiling((double)Total / TamanhoPagina) : 0;
    public bool TemProxima => Pagina < TotalPaginas;
    public bool TemAnterior => Pagina > 1;
}


// ─── Enums ───────────────────────────────────────────────────
namespace BCSoftware.Estoque.Domain.Enums;

public enum TipoMovimentacao
{
    Entrada, Saida,
    AjustePositivo, AjusteNegativo,
    TransferenciaEntrada, TransferenciaSaida,
    Producao, Perda, Quebra,
    DevolucaoCompra, DevolucaoVenda
}

public enum ClassificacaoABC { A, B, C }
public enum StatusInventario { Pendente, EmAndamento, AguardandoRecontagem, Finalizado, Cancelado }
public enum TipoInventario { Anual, Rotativo, Spot }


// ─── Domain Events ───────────────────────────────────────────
namespace BCSoftware.Estoque.Domain.Events;

public record ProdutoCadastradoEvent(Guid ProdutoId, string Nome, Guid UsuarioId) : IDomainEvent
{ public DateTime OcorridoEm { get; } = DateTime.UtcNow; }

public record ProdutoAtualizadoEvent(Guid ProdutoId, string Nome) : IDomainEvent
{ public DateTime OcorridoEm { get; } = DateTime.UtcNow; }

public record ProdutoDesativadoEvent(Guid ProdutoId, string Nome, Guid UsuarioId) : IDomainEvent
{ public DateTime OcorridoEm { get; } = DateTime.UtcNow; }

public record ProdutoReativadoEvent(Guid ProdutoId, string Nome) : IDomainEvent
{ public DateTime OcorridoEm { get; } = DateTime.UtcNow; }

public record MovimentacaoRegistradaEvent(
    Guid ProdutoId, TipoMovimentacao Tipo,
    decimal Quantidade, Guid UsuarioId) : IDomainEvent
{ public DateTime OcorridoEm { get; } = DateTime.UtcNow; }

public record EstoqueBaixoEvent(
    Guid ProdutoId, string NomeProduto,
    decimal QuantidadeAtual, decimal EstoqueMinimo) : IDomainEvent
{ public DateTime OcorridoEm { get; } = DateTime.UtcNow; }

public record InventarioFinalizadoEvent(int InventarioId, Guid AprovadoPor) : IDomainEvent
{ public DateTime OcorridoEm { get; } = DateTime.UtcNow; }


// ─── Exceptions ──────────────────────────────────────────────
namespace BCSoftware.Estoque.Domain.Exceptions;

public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
    public DomainException(string message, Exception inner) : base(message, inner) { }
}

public class EstoqueInsuficienteException : DomainException
{
    public Guid ProdutoId { get; }
    public decimal Disponivel { get; }
    public decimal Solicitado { get; }

    public EstoqueInsuficienteException(Guid produtoId, decimal disponivel, decimal solicitado)
        : base($"Estoque insuficiente. Disponível: {disponivel}, Solicitado: {solicitado}.")
    {
        ProdutoId = produtoId;
        Disponivel = disponivel;
        Solicitado = solicitado;
    }
}

public class ProdutoNaoEncontradoException : DomainException
{
    public ProdutoNaoEncontradoException(Guid id)
        : base($"Produto '{id}' não encontrado.") { }
    public ProdutoNaoEncontradoException(string codigo)
        : base($"Produto com código '{codigo}' não encontrado.") { }
}

public class InventarioEmAndamentoException : DomainException
{
    public InventarioEmAndamentoException()
        : base("Já existe um inventário em andamento. Finalize-o antes de iniciar outro.") { }
}
