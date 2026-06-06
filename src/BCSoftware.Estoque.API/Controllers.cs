// ============================================================
// BCSoftware.Estoque.API — Controllers CORRIGIDOS v1.1
// BUG#6 FIX: todos os using statements adicionados
// ============================================================

// BUG#6 FIX — using statements completos
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;          // [Authorize] — FALTAVA
using Microsoft.AspNetCore.RateLimiting;
using MediatR;                                     // IMediator — FALTAVA
using Asp.Versioning;
using System.Security.Claims;                      // ClaimTypes — FALTAVA
using BCSoftware.Estoque.Application.Commands.Produtos;
using BCSoftware.Estoque.Application.Commands.Movimentacoes;
using BCSoftware.Estoque.Application.Queries.Dashboard;
using BCSoftware.Estoque.Application.DTOs;
using BCSoftware.Estoque.Domain.Exceptions;       // DomainException — FALTAVA

namespace BCSoftware.Estoque.API.Controllers.v1;

// ─── BaseController ──────────────────────────────────────────
[ApiController]
public abstract class BaseController : ControllerBase
{
    protected Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : Guid.Empty;

    protected string CurrentUserEmail =>
        User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;

    protected string CurrentUserRole =>
        User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
}

// ─── AuthController ──────────────────────────────────────────
/// <summary>Autenticação e controle de acesso</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/[controller]")]
[EnableRateLimiting("auth")]
public class AuthController : BaseController
{
    private readonly IMediator _mediator;
    public AuthController(IMediator mediator) => _mediator = mediator;

    /// <summary>Realiza login e retorna JWT + Refresh Token</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<LoginResponseDto>), 200)]
    [ProducesResponseType(typeof(ApiResponse<object>), 401)]
    public async Task<IActionResult> Login([FromBody] LoginCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : Unauthorized(ApiResponse.Error(result.Error!));
    }

    /// <summary>Renova o access token via refresh token</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ApiResponse<LoginResponseDto>), 200)]
    public async Task<IActionResult> Refresh([FromBody] RefreshTokenCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : Unauthorized(ApiResponse.Error(result.Error!));
    }

    /// <summary>Encerra sessão e revoga refresh token</summary>
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout([FromBody] LogoutCommand command, CancellationToken ct)
    {
        await _mediator.Send(command with { UsuarioId = CurrentUserId }, ct);
        return Ok(ApiResponse.Success("Sessão encerrada com sucesso."));
    }

    /// <summary>Solicita e-mail de recuperação de senha</summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordCommand command, CancellationToken ct)
    {
        await _mediator.Send(command, ct);
        // Resposta genérica por segurança — não revela se e-mail existe
        return Ok(ApiResponse.Success(
            "Se o e-mail estiver cadastrado, você receberá as instruções em breve."));
    }

    /// <summary>Redefine senha com token de recuperação</summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success("Senha alterada com sucesso."))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    /// <summary>Habilita MFA para o usuário autenticado</summary>
    [HttpPost("mfa/enable")]
    [Authorize]
    public async Task<IActionResult> EnableMfa(CancellationToken ct)
    {
        var result = await _mediator.Send(new EnableMfaCommand(CurrentUserId), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    /// <summary>Valida código TOTP do autenticador</summary>
    [HttpPost("mfa/validate")]
    [AllowAnonymous]
    public async Task<IActionResult> ValidateMfa(
        [FromBody] ValidateMfaCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : Unauthorized(ApiResponse.Error(result.Error!));
    }
}

// ─── ProdutosController ──────────────────────────────────────
/// <summary>CRUD completo de produtos</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public class ProdutosController : BaseController
{
    private readonly IMediator _mediator;
    public ProdutosController(IMediator mediator) => _mediator = mediator;

    /// <summary>Lista produtos com paginação, filtros e ordenação</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<ProdutoDto>), 200)]
    public async Task<IActionResult> Listar(
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanhoPagina = 20,
        [FromQuery] string? busca = null,
        [FromQuery] int? categoriaId = null,
        [FromQuery] bool? ativo = true,
        [FromQuery] string? statusEstoque = null,
        [FromQuery] string ordenarPor = "nome",
        [FromQuery] string direcao = "asc",
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new ListarProdutosQuery(pagina, tamanhoPagina, busca,
                categoriaId, ativo, statusEstoque, ordenarPor, direcao), ct);
        return Ok(result);
    }

    /// <summary>Obtém produto por ID com dados completos</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<ProdutoDetalhadoDto>), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(new ObterProdutoPorIdQuery(id), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : NotFound(ApiResponse.Error(result.Error!));
    }

    /// <summary>Busca produto por código de barras/EAN/SKU</summary>
    [HttpGet("barcode/{codigo}")]
    [ProducesResponseType(typeof(ApiResponse<ProdutoDto>), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> BuscarPorCodigoBarras(string codigo, CancellationToken ct)
    {
        var result = await _mediator.Send(new BuscarProdutoPorCodigoBarrasQuery(codigo), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : NotFound(ApiResponse.Error(result.Error!));
    }

    /// <summary>Cria novo produto</summary>
    [HttpPost]
    [Authorize(Policy = "Supervisor")]
    [ProducesResponseType(typeof(ApiResponse<ProdutoDto>), 201)]
    [ProducesResponseType(typeof(ValidationProblemDetails), 400)]
    public async Task<IActionResult> Criar(
        [FromBody] CriarProdutoCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(ApiResponse.Error(result.Error!));
        return CreatedAtAction(nameof(ObterPorId),
            new { id = result.Data!.Id }, ApiResponse.Success(result.Data));
    }

    /// <summary>Atualiza produto existente</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "Supervisor")]
    [ProducesResponseType(typeof(ApiResponse<ProdutoDto>), 200)]
    public async Task<IActionResult> Atualizar(
        Guid id, [FromBody] EditarProdutoCommand command, CancellationToken ct)
    {
        if (id != command.Id) return BadRequest(ApiResponse.Error("ID da URL não confere com o corpo da requisição."));
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    /// <summary>Desativa produto (exclusão lógica)</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "Admin")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new ExcluirProdutoCommand(id, CurrentUserId), ct);
        return result.IsSuccess ? NoContent() : BadRequest(ApiResponse.Error(result.Error!));
    }

    /// <summary>Importação em lote (Excel/CSV/XML)</summary>
    [HttpPost("importar")]
    [Authorize(Policy = "Admin")]
    [RequestSizeLimit(50_000_000)]
    public async Task<IActionResult> Importar(
        [FromForm] IFormFile arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0)
            return BadRequest(ApiResponse.Error("Arquivo inválido ou vazio."));
        var result = await _mediator.Send(new ImportarProdutosCommand(arquivo), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }
}

// ─── EstoqueController ───────────────────────────────────────
/// <summary>Consulta de posição de estoque</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public class EstoqueController : BaseController
{
    private readonly IMediator _mediator;
    public EstoqueController(IMediator mediator) => _mediator = mediator;

    /// <summary>Posição geral de estoque com filtros</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<EstoqueDto>), 200)]
    public async Task<IActionResult> PosicaoEstoque(
        [FromQuery] string? filtro = null,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanhoPagina = 50,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new ObterPosicaoEstoqueQuery(filtro, pagina, tamanhoPagina), ct);
        return Ok(result);
    }

    /// <summary>Posição de estoque de um produto específico</summary>
    [HttpGet("{produtoId:guid}")]
    [ProducesResponseType(typeof(ApiResponse<EstoqueDto>), 200)]
    [ProducesResponseType(404)]
    public async Task<IActionResult> PosicaoProduto(Guid produtoId, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new ObterEstoqueProdutoQuery(produtoId), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : NotFound(ApiResponse.Error(result.Error!));
    }
}

// ─── MovimentacoesController ─────────────────────────────────
/// <summary>Entradas, saídas, ajustes e transferências</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public class MovimentacoesController : BaseController
{
    private readonly IMediator _mediator;
    public MovimentacoesController(IMediator mediator) => _mediator = mediator;

    /// <summary>Lista movimentações com filtros</summary>
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] Guid? produtoId = null,
        [FromQuery] string? tipo = null,
        [FromQuery] DateTime? de = null,
        [FromQuery] DateTime? ate = null,
        [FromQuery] int pagina = 1,
        [FromQuery] int tamanhoPagina = 50,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new ListarMovimentacoesQuery(produtoId, tipo, de, ate, pagina, tamanhoPagina), ct);
        return Ok(result);
    }

    /// <summary>Registra entrada de mercadoria</summary>
    [HttpPost("entrada")]
    [ProducesResponseType(typeof(ApiResponse<MovimentacaoDto>), 201)]
    public async Task<IActionResult> Entrada(
        [FromBody] RegistrarEntradaCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(201, ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    /// <summary>Registra saída de mercadoria</summary>
    [HttpPost("saida")]
    [ProducesResponseType(typeof(ApiResponse<MovimentacaoDto>), 201)]
    public async Task<IActionResult> Saida(
        [FromBody] RegistrarSaidaCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(201, ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    /// <summary>Registra ajuste de estoque (requer Supervisor)</summary>
    [HttpPost("ajuste")]
    [Authorize(Policy = "Supervisor")]
    public async Task<IActionResult> Ajuste(
        [FromBody] AjustarEstoqueCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    /// <summary>Transferência entre locais (requer Supervisor)</summary>
    [HttpPost("transferencia")]
    [Authorize(Policy = "Supervisor")]
    public async Task<IActionResult> Transferencia(
        [FromBody] RegistrarTransferenciaCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }
}

// ─── DashboardController ─────────────────────────────────────
/// <summary>KPIs e gráficos do dashboard executivo</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public class DashboardController : BaseController
{
    private readonly IMediator _mediator;
    public DashboardController(IMediator mediator) => _mediator = mediator;

    /// <summary>KPIs principais do dashboard</summary>
    [HttpGet("kpis")]
    [ProducesResponseType(typeof(ApiResponse<DashboardKPIsDto>), 200)]
    public async Task<IActionResult> Kpis(
        [FromQuery] DateTime? de = null,
        [FromQuery] DateTime? ate = null,
        [FromQuery] string periodo = "mes",
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new ObterKPIsDashboardQuery(de, ate, periodo), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    /// <summary>Gráfico Entradas x Saídas por período</summary>
    [HttpGet("graficos/entradas-saidas")]
    public async Task<IActionResult> GraficoEntradasSaidas(
        [FromQuery] string periodo = "mes", CancellationToken ct = default)
    {
        var result = await _mediator.Send(new ObterGraficoEntradasSaidasQuery(periodo), ct);
        return Ok(ApiResponse.Success(result.Data));
    }

    /// <summary>Dados da Curva ABC</summary>
    [HttpGet("graficos/curva-abc")]
    public async Task<IActionResult> CurvaABC(CancellationToken ct)
    {
        var result = await _mediator.Send(new ObterCurvaABCQuery(), ct);
        return Ok(ApiResponse.Success(result.Data));
    }

    /// <summary>Top N produtos mais movimentados</summary>
    [HttpGet("top-produtos")]
    public async Task<IActionResult> TopProdutos(
        [FromQuery] int quantidade = 10,
        [FromQuery] string periodo = "mes",
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new ObterTopProdutosQuery(quantidade, periodo), ct);
        return Ok(ApiResponse.Success(result.Data));
    }
}

// ─── InventarioController ────────────────────────────────────
/// <summary>Inventário anual e rotativo</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public class InventarioController : BaseController
{
    private readonly IMediator _mediator;
    public InventarioController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] int pagina = 1, CancellationToken ct = default)
        => Ok(await _mediator.Send(new ListarInventariosQuery(pagina), ct));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObterPorId(int id, CancellationToken ct)
    {
        var result = await _mediator.Send(new ObterInventarioQuery(id), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : NotFound(ApiResponse.Error(result.Error!));
    }

    [HttpPost("iniciar")]
    [Authorize(Policy = "Supervisor")]
    public async Task<IActionResult> Iniciar(
        [FromBody] IniciarInventarioCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(
            command with { CriadoPor = CurrentUserId }, ct);
        return result.IsSuccess
            ? StatusCode(201, ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    [HttpPut("{id:int}/contar")]
    public async Task<IActionResult> RegistrarContagem(
        int id, [FromBody] RegistrarContagemCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(
            command with { InventarioId = id, ContadoPor = CurrentUserId }, ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    [HttpPut("{id:int}/recontar")]
    public async Task<IActionResult> RegistrarRecontagem(
        int id, [FromBody] RegistrarRecontagemCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(
            command with { InventarioId = id, RecontadoPor = CurrentUserId }, ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    [HttpPost("{id:int}/finalizar")]
    [Authorize(Policy = "Admin")]
    public async Task<IActionResult> Finalizar(int id, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new FinalizarInventarioCommand(id, CurrentUserId), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    [HttpGet("{id:int}/divergencias")]
    public async Task<IActionResult> Divergencias(int id, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new ObterDivergenciasInventarioQuery(id), ct);
        return Ok(ApiResponse.Success(result.Data));
    }
}

// ─── RelatoriosController ────────────────────────────────────
/// <summary>Geração de relatórios em PDF, Excel e CSV</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public class RelatoriosController : BaseController
{
    private readonly IMediator _mediator;
    public RelatoriosController(IMediator mediator) => _mediator = mediator;

    [HttpGet("estoque")]
    public async Task<IActionResult> RelatorioEstoque(
        [FromQuery] string filtro = "todos",
        [FromQuery] string formato = "pdf",
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new GerarRelatorioEstoqueQuery(filtro, formato), ct);
        return File(result.Dados, result.ContentType, result.NomeArquivo);
    }

    [HttpGet("curva-abc")]
    public async Task<IActionResult> CurvaABC(
        [FromQuery] string formato = "pdf",
        [FromQuery] int meses = 12,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new GerarRelatorioCurvaABCQuery(meses, formato), ct);
        return File(result.Dados, result.ContentType, result.NomeArquivo);
    }

    [HttpGet("markup")]
    public async Task<IActionResult> Markup(
        [FromQuery] string formato = "excel",
        [FromQuery] int? categoriaId = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new GerarRelatorioMarkupQuery(formato, categoriaId), ct);
        return File(result.Dados, result.ContentType, result.NomeArquivo);
    }

    [HttpGet("movimentacoes")]
    public async Task<IActionResult> Movimentacoes(
        [FromQuery] DateTime? de = null,
        [FromQuery] DateTime? ate = null,
        [FromQuery] string formato = "excel",
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new GerarRelatorioMovimentacoesQuery(de, ate, formato), ct);
        return File(result.Dados, result.ContentType, result.NomeArquivo);
    }

    [HttpGet("inventario-anual")]
    public async Task<IActionResult> InventarioAnual(
        [FromQuery] int? inventarioId = null,
        [FromQuery] string formato = "pdf",
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new GerarRelatorioInventarioQuery(inventarioId, formato), ct);
        return File(result.Dados, result.ContentType, result.NomeArquivo);
    }
}

// ─── ImportacaoController ────────────────────────────────────
/// <summary>Importação de documentos e OCR</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = "Supervisor")]
public class ImportacaoController : BaseController
{
    private readonly IMediator _mediator;
    public ImportacaoController(IMediator mediator) => _mediator = mediator;

    [HttpPost("xml")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> ImportarXml(
        [FromForm] IFormFile arquivo, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new ImportarXmlNfeCommand(arquivo, CurrentUserId), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    [HttpPost("excel")]
    [RequestSizeLimit(50_000_000)]
    public async Task<IActionResult> ImportarExcel(
        [FromForm] IFormFile arquivo, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new ImportarExcelCommand(arquivo, CurrentUserId), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    [HttpPost("csv")]
    [RequestSizeLimit(50_000_000)]
    public async Task<IActionResult> ImportarCsv(
        [FromForm] IFormFile arquivo, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new ImportarCsvCommand(arquivo, CurrentUserId), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    /// <summary>OCR: processa imagem de nota fiscal e extrai dados</summary>
    [HttpPost("ocr")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> ProcessarOcr(
        [FromForm] IFormFile imagem, CancellationToken ct)
    {
        if (imagem is null || imagem.Length == 0)
            return BadRequest(ApiResponse.Error("Imagem inválida ou vazia."));
        var result = await _mediator.Send(
            new ProcessarOcrNotaFiscalCommand(imagem, CurrentUserId), ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }

    /// <summary>Confirma importação OCR após revisão do usuário</summary>
    [HttpPost("ocr/{importacaoId:guid}/confirmar")]
    public async Task<IActionResult> ConfirmarOcr(
        Guid importacaoId, [FromBody] ConfirmarImportacaoOcrCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(
            command with { ImportacaoId = importacaoId, ConfirmadoPor = CurrentUserId }, ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success(result.Data))
            : BadRequest(ApiResponse.Error(result.Error!));
    }
}

// ─── ConfiguracoesController ─────────────────────────────────
/// <summary>Configurações de campos obrigatórios/opcionais</summary>
[ApiController]
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = "Admin")]
public class ConfiguracoesController : BaseController
{
    private readonly IMediator _mediator;
    public ConfiguracoesController(IMediator mediator) => _mediator = mediator;

    [HttpGet("campos/{entidade}")]
    public async Task<IActionResult> ObterCampos(string entidade, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new ObterConfiguracaoCamposQuery(entidade), ct);
        return Ok(ApiResponse.Success(result.Data));
    }

    [HttpPut("campos")]
    public async Task<IActionResult> AtualizarCampos(
        [FromBody] AtualizarConfiguracaoCamposCommand command, CancellationToken ct)
    {
        var result = await _mediator.Send(
            command with { AtualizadoPor = CurrentUserId }, ct);
        return result.IsSuccess
            ? Ok(ApiResponse.Success("Configurações salvas."))
            : BadRequest(ApiResponse.Error(result.Error!));
    }
}

// ─── Middleware: ExceptionMiddleware ─────────────────────────
namespace BCSoftware.Estoque.API.Middleware;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    { _next = next; _logger = logger; }

    public async Task InvokeAsync(HttpContext context)
    {
        try { await _next(context); }
        catch (ValidationException ex)
        {
            context.Response.StatusCode = 400;
            context.Response.ContentType = "application/json";
            var errors = ex.Errors.Select(e => e.ErrorMessage).ToList();
            await context.Response.WriteAsJsonAsync(
                new { success = false, errors, timestamp = DateTime.UtcNow });
        }
        catch (DomainException ex)
        {
            context.Response.StatusCode = 400;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(
                ApiResponse.Error(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning("Acesso negado: {Message}", ex.Message);
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(
                ApiResponse.Error("Acesso negado."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro não tratado: {Message}", ex.Message);
            context.Response.StatusCode = 500;
            await context.Response.WriteAsJsonAsync(
                ApiResponse.Error("Erro interno do servidor. Contate o suporte."));
        }
    }
}

// ─── ApiResponse helpers ─────────────────────────────────────
public class ApiResponse<T>
{
    public bool Success { get; init; }
    public T? Data { get; init; }
    public string? Message { get; init; }
    public string? Error { get; init; }
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
}

public static class ApiResponse
{
    public static ApiResponse<T> Success<T>(T data, string? message = null) =>
        new() { Success = true, Data = data, Message = message };

    public static ApiResponse<object> Error(string error) =>
        new() { Success = false, Error = error };
}

public class PagedResponse<T>
{
    public List<T> Items { get; set; } = new();
    public int Total { get; set; }
    public int Pagina { get; set; }
    public int TamanhoPagina { get; set; }
    public int TotalPaginas => TamanhoPagina > 0
        ? (int)Math.Ceiling((double)Total / TamanhoPagina) : 0;
    public bool TemProxima => Pagina < TotalPaginas;
    public bool TemAnterior => Pagina > 1;
}
