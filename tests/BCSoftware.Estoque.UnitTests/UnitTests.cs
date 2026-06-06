// ============================================================
// BCSoftware.Estoque.UnitTests — CORRIGIDO v1.1
// BUG#9 FIX: ProdutoDto instanciado com todos os 18 parâmetros
// ============================================================

namespace BCSoftware.Estoque.UnitTests.Domain;

// ─── Produto Tests ───────────────────────────────────────────
public class ProdutoTests
{
    private static Produto CriarProdutoValido(
        string codigo = "PROD-001", string nome = "Produto Teste") =>
        Produto.Criar(codigo, nome, 1,
            Preco.Criar(10m, 25m), 5m, Guid.NewGuid());

    [Fact]
    public void Criar_ComDadosValidos_DeveCriarProdutoCorreto()
    {
        var produto = CriarProdutoValido();

        produto.Should().NotBeNull();
        produto.Id.Should().NotBeEmpty();
        produto.CodigoInterno.Should().Be("PROD-001");
        produto.Nome.Should().Be("Produto Teste");
        produto.Ativo.Should().BeTrue();
        produto.CriadoEm.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(3));
        produto.DomainEvents.Should().ContainSingle(e => e is ProdutoCadastradoEvent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Criar_ComCodigoInternoInvalido_DeveLancarDomainException(string codigo)
    {
        var act = () => Produto.Criar(codigo, "Nome", 1,
            Preco.Criar(10m, 25m), 5m, Guid.NewGuid());
        act.Should().Throw<DomainException>().WithMessage("*Código interno*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Criar_ComNomeInvalido_DeveLancarDomainException(string nome)
    {
        var act = () => Produto.Criar("COD-001", nome, 1,
            Preco.Criar(10m, 25m), 5m, Guid.NewGuid());
        act.Should().Throw<DomainException>().WithMessage("*Nome*");
    }

    [Fact]
    public void Criar_CodigoDeveSerNormalizadoMaiusculas()
    {
        var produto = Produto.Criar("prod-001", "Nome", 1,
            Preco.Criar(10m, 25m), 5m, Guid.NewGuid());
        produto.CodigoInterno.Should().Be("PROD-001");
    }

    [Fact]
    public void Atualizar_ComDadosValidos_DeveAlterarCampos()
    {
        var produto = CriarProdutoValido();
        produto.ClearDomainEvents();

        produto.Atualizar("Novo Nome", descricao: "Nova Descrição",
            estoqueMinimo: 10m, localizacaoFisica: "A1-B2");

        produto.Nome.Should().Be("Novo Nome");
        produto.Descricao.Should().Be("Nova Descrição");
        produto.EstoqueMinimo.Should().Be(10m);
        produto.LocalizacaoFisica.Should().Be("A1-B2");
        produto.DomainEvents.Should().ContainSingle(e => e is ProdutoAtualizadoEvent);
    }

    // BUG#1 FIX — verificar que AtualizarDimensoes() funciona corretamente
    [Fact]
    public void AtualizarDimensoes_DeveSetarDimensoesCorretamente()
    {
        var produto = CriarProdutoValido();
        var dimensoes = new Dimensoes(1.5m, 30m, 20m, 10m, null);

        produto.AtualizarDimensoes(dimensoes);

        produto.Dimensoes.Should().NotBeNull();
        produto.Dimensoes!.PesoKg.Should().Be(1.5m);
        produto.Dimensoes.AlturaCm.Should().Be(30m);
    }

    [Fact]
    public void Desativar_ProdutoAtivo_DeveDesativarEDispararEvento()
    {
        var produto = CriarProdutoValido();
        produto.ClearDomainEvents();

        produto.Desativar(Guid.NewGuid());

        produto.Ativo.Should().BeFalse();
        produto.DomainEvents.Should().ContainSingle(e => e is ProdutoDesativadoEvent);
    }

    [Fact]
    public void Desativar_ProdutoJaInativo_DeveLancarException()
    {
        var produto = CriarProdutoValido();
        produto.Desativar(Guid.NewGuid());

        var act = () => produto.Desativar(Guid.NewGuid());
        act.Should().Throw<DomainException>().WithMessage("*inativo*");
    }

    [Fact]
    public void Reativar_ProdutoInativo_DeveReativar()
    {
        var produto = CriarProdutoValido();
        produto.Desativar(Guid.NewGuid());
        produto.ClearDomainEvents();

        produto.Reativar();

        produto.Ativo.Should().BeTrue();
    }

    [Fact]
    public void Reativar_ProdutoJaAtivo_DeveLancarException()
    {
        var produto = CriarProdutoValido();
        var act = () => produto.Reativar();
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(30, true)]
    [InlineData(31, false)]
    [InlineData(60, false)]
    public void EstaProximoDoVencimento_30Dias_DeveRetornarCorreto(
        int diasRestantes, bool esperado)
    {
        var produto = CriarProdutoValido();
        produto.Atualizar(produto.Nome,
            dataValidade: DateTime.UtcNow.AddDays(diasRestantes));

        produto.EstaProximoDoVencimento(30).Should().Be(esperado);
    }

    [Fact]
    public void EstaProximoDoVencimento_SemValidade_DeveRetornarFalse()
    {
        var produto = CriarProdutoValido();
        produto.EstaProximoDoVencimento().Should().BeFalse();
    }
}


// ─── Preco ValueObject Tests ─────────────────────────────────
public class PrecoTests
{
    [Theory]
    [InlineData(10, 20, 50)]
    [InlineData(10, 25, 60)]
    [InlineData(0,  0,   0)]
    [InlineData(5, 10, 50)]
    public void Margem_DeveSerCalculadaCorretamente(
        decimal compra, decimal venda, decimal esperada)
    {
        Preco.Criar(compra, venda).Margem
            .Should().BeApproximately(esperada, 0.01m);
    }

    [Theory]
    [InlineData(10, 20, 100)]
    [InlineData(10, 15,  50)]
    [InlineData(10, 25, 150)]
    public void Markup_DeveSerCalculadoCorretamente(
        decimal compra, decimal venda, decimal esperado)
    {
        Preco.Criar(compra, venda).Markup
            .Should().BeApproximately(esperado, 0.01m);
    }

    [Fact]
    public void Criar_ComValorCompraNegativo_DeveLancarException()
    {
        var act = () => Preco.Criar(-1m, 10m);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Criar_ComValorVendaNegativo_DeveLancarException()
    {
        var act = () => Preco.Criar(5m, -1m);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Preco_MesmoValor_DeveSerIgual()
    {
        Preco.Criar(10m, 25m).Should().Be(Preco.Criar(10m, 25m));
    }

    [Fact]
    public void Preco_ValoresDiferentes_NaoDeveSerIgual()
    {
        Preco.Criar(10m, 25m).Should().NotBe(Preco.Criar(10m, 30m));
    }
}


// ─── EstoqueItem Tests ───────────────────────────────────────
public class EstoqueItemTests
{
    // BUG#2 FIX — verificar que CriadoEm é inicializado
    [Fact]
    public void Criar_DeveTerCriadoEmInicializado()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        item.CriadoEm.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(3));
        item.AtualizadoEm.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(3));
    }

    [Fact]
    public void Entrada_QuantidadePositiva_DeveAumentarSaldo()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        item.Entrada(100m, 5m);
        item.QuantidadeAtual.Should().Be(100m);
        item.CustoMedio.Should().Be(5m);
    }

    [Fact]
    public void Entrada_DeveCalcularCustoMedioPonderado()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        item.Entrada(100m, 5m);    // 100 @ 5 = 500
        item.Entrada(50m,  8m);    // 50  @ 8 = 400 | CM = 900/150 = 6
        item.CustoMedio.Should().BeApproximately(6m, 0.001m);
        item.QuantidadeAtual.Should().Be(150m);
    }

    [Fact]
    public void Entrada_CustoZero_DevePermitir()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        var act = () => item.Entrada(10m, 0m);
        act.Should().NotThrow();
    }

    [Fact]
    public void Entrada_QuantidadeZero_DeveLancarException()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        var act = () => item.Entrada(0m, 5m);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Entrada_QuantidadeNegativa_DeveLancarException()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        var act = () => item.Entrada(-10m, 5m);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Saida_QuantidadeValida_DeveReduzirSaldo()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        item.Entrada(100m, 5m);
        item.Saida(30m);
        item.QuantidadeAtual.Should().Be(70m);
    }

    [Fact]
    public void Saida_MaiorQueSaldo_DeveLancarEstoqueInsuficiente()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        item.Entrada(50m, 5m);
        var act = () => item.Saida(100m);
        act.Should().Throw<EstoqueInsuficienteException>();
    }

    [Fact]
    public void Saida_QuantidadeZero_DeveLancarException()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        item.Entrada(50m, 5m);
        var act = () => item.Saida(0m);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Ajustar_DeveDefinirQuantidadeExata()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        item.Entrada(100m, 5m);
        item.Ajustar(85m);
        item.QuantidadeAtual.Should().Be(85m);
    }

    [Fact]
    public void Ajustar_QuantidadeNegativa_DeveLancarException()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        var act = () => item.Ajustar(-1m);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void ValorTotalEstoque_DeveSerQuantidadeVezesCustoMedio()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        item.Entrada(100m, 7.50m);
        item.ValorTotalEstoque.Should().Be(750m);
    }

    [Fact]
    public void QuantidadeDisponivel_DeveDescontarReservada()
    {
        var item = EstoqueItem.Criar(Guid.NewGuid());
        item.Entrada(100m, 5m);
        item.Reservar(20m);
        item.QuantidadeDisponivel.Should().Be(80m);
    }
}


// ─── CriarProdutoCommandHandler Tests ────────────────────────
public class CriarProdutoCommandHandlerTests
{
    private readonly Mock<IProdutoRepository>  _produtoRepo  = new();
    private readonly Mock<IEstoqueRepository>  _estoqueRepo  = new();
    private readonly Mock<IUnitOfWork>         _uow          = new();
    private readonly Mock<ICurrentUserService> _currentUser  = new();
    private readonly Mock<IMapper>             _mapper       = new();
    private readonly Mock<ILogger<CriarProdutoCommandHandler>> _logger = new();

    private CriarProdutoCommandHandler CriarHandler() =>
        new(_produtoRepo.Object, _estoqueRepo.Object, _uow.Object,
            _currentUser.Object, _mapper.Object, _logger.Object);

    public CriarProdutoCommandHandlerTests()
    {
        _currentUser.Setup(x => x.UserId).Returns(Guid.NewGuid());
        _uow.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _produtoRepo.Setup(x => x.ExistePorCodigoInternoAsync(
            It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _produtoRepo.Setup(x => x.ExistePorCodigoBarrasAsync(
            It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // BUG#9 FIX — ProdutoDto com 18 parâmetros na ordem correta
        _mapper.Setup(x => x.Map<ProdutoDto>(It.IsAny<Produto>()))
            .Returns(new ProdutoDto(
                Guid.NewGuid(),   // Id
                "PROD-001",       // CodigoInterno
                null,             // CodigoBarras
                null,             // Sku
                "Produto Teste",  // Nome
                null,             // Descricao
                "Matéria-Prima",  // Categoria
                "UN",             // UnidadeMedida
                10m,              // ValorCompra
                25m,              // ValorVenda
                60m,              // Margem
                150m,             // Markup
                5m,               // EstoqueMinimo
                0m,               // EstoqueMaximo
                null,             // QuantidadeAtual
                null,             // StatusEstoque
                true,             // Ativo
                DateTime.UtcNow   // CriadoEm
            ));
    }

    [Fact]
    public async Task Handle_ComDadosValidos_DeveCriarProdutoEEstoque()
    {
        var command = new CriarProdutoCommand(
            "PROD-001", "Produto Teste", 1, 10m, 25m, 5m);

        var result = await CriarHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.CodigoInterno.Should().Be("PROD-001");

        _produtoRepo.Verify(x => x.AddAsync(
            It.IsAny<Produto>(), It.IsAny<CancellationToken>()), Times.Once);
        _estoqueRepo.Verify(x => x.AddAsync(
            It.IsAny<EstoqueItem>(), It.IsAny<CancellationToken>()), Times.Once);
        _uow.Verify(x => x.SaveChangesAsync(
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_CodigoInternoJaExiste_DeveRetornarFalha()
    {
        _produtoRepo.Setup(x => x.ExistePorCodigoInternoAsync(
            "EXIST", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await CriarHandler()
            .Handle(new CriarProdutoCommand("EXIST", "Nome", 1, 10m, 25m, 5m),
                CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("Código interno");
        _produtoRepo.Verify(x => x.AddAsync(
            It.IsAny<Produto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_CodigoBarrasDuplicado_DeveRetornarFalha()
    {
        _produtoRepo.Setup(x => x.ExistePorCodigoBarrasAsync(
            "7891234567890", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await CriarHandler()
            .Handle(new CriarProdutoCommand(
                "NEW-001", "Nome", 1, 10m, 25m, 5m,
                CodigoBarras: "7891234567890"),
                CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("Código de barras");
    }
}


// ─── Validator Tests ─────────────────────────────────────────
public class CriarProdutoValidatorTests
{
    private readonly CriarProdutoCommandValidator _validator = new();

    [Fact]
    public void Validate_ComandoValido_DevePassar()
    {
        var cmd = new CriarProdutoCommand("COD-001", "Nome", 1, 10m, 25m, 5m);
        _validator.Validate(cmd).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_CodigoVazio_DeveFalhar(string codigo)
    {
        var cmd = new CriarProdutoCommand(codigo, "Nome", 1, 10m, 25m, 5m);
        _validator.Validate(cmd).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_CodigoMuitoLongo_DeveFalhar()
    {
        var cmd = new CriarProdutoCommand(new string('A', 51), "Nome", 1, 10m, 25m, 5m);
        _validator.Validate(cmd).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_ValorCompraNegatico_DeveFalhar()
    {
        var cmd = new CriarProdutoCommand("COD", "Nome", 1, -1m, 25m, 5m);
        var result = _validator.Validate(cmd);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "ValorCompra");
    }

    [Fact]
    public void Validate_DataValidadePassada_DeveFalhar()
    {
        var cmd = new CriarProdutoCommand("COD", "Nome", 1, 10m, 25m, 5m,
            DataValidade: DateTime.Today.AddDays(-1));
        _validator.Validate(cmd).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_CategoriaSemId_DeveFalhar()
    {
        var cmd = new CriarProdutoCommand("COD", "Nome", 0, 10m, 25m, 5m);
        _validator.Validate(cmd).IsValid.Should().BeFalse();
    }
}
