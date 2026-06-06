// ============================================================
// BCSoftware Estoque — Cypress E2E Tests CORRIGIDO v1.1
// BUG#5 FIX: padronizado para CommonJS (require) em todos os arquivos
// ============================================================

// ─── cypress.config.js ───────────────────────────────────────
// BUG#5 FIX — require() CJS consistente em todo o projeto
const { defineConfig } = require('cypress');

module.exports = defineConfig({
  e2e: {
    baseUrl: 'http://localhost:8080',
    specPattern: 'cypress/e2e/**/*.cy.js',
    supportFile: 'cypress/support/e2e.js',
    videosFolder: 'cypress/videos',
    screenshotsFolder: 'cypress/screenshots',
    viewportWidth: 1280,
    viewportHeight: 720,
    defaultCommandTimeout: 10000,
    requestTimeout: 15000,
    responseTimeout: 15000,
    pageLoadTimeout: 30000,
    retries: { runMode: 2, openMode: 0 },
    env: {
      apiUrl: 'http://localhost:5000',
      adminEmail: 'admin@bcsoftware.com',
      adminPassword: '123456'
    },
    setupNodeEvents(on, config) {
      on('task', {
        log(message)   { console.log(message);   return null; },
        table(message) { console.table(message); return null; }
      });
      return config;
    }
  }
});


// ─── cypress/support/e2e.js ──────────────────────────────────
// BUG#5 FIX — require() em vez de import
// require('./commands');   ← colocar no arquivo real

// ─── cypress/support/commands.js ─────────────────────────────
// BUG#5 FIX — nenhum import/export; apenas Cypress.Commands.add()

Cypress.Commands.add('loginViaApi', (email, password) => {
  cy.request({
    method: 'POST',
    url: `${Cypress.env('apiUrl')}/api/v1/auth/login`,
    body: { email, password },
    failOnStatusCode: false
  }).then((response) => {
    if (response.status === 200 && response.body?.data) {
      window.localStorage.setItem('accessToken',  response.body.data.accessToken);
      window.localStorage.setItem('refreshToken', response.body.data.refreshToken);
      // BUG#10 FIX — armazena refresh token para uso em testes
      Cypress.env('currentRefreshToken', response.body.data.refreshToken);
    }
  });
});

Cypress.Commands.add('loginAdmin', () => {
  cy.loginViaApi(
    Cypress.env('adminEmail'),
    Cypress.env('adminPassword')
  );
  cy.visit('/');
});

Cypress.Commands.add('criarProdutoViaApi', (dados = {}) => {
  const payload = {
    codigoInterno: `CYP${Date.now()}`,
    nome: 'Produto Cypress',
    categoriaId: 1,
    valorCompra: 10,
    valorVenda: 25,
    estoqueMinimo: 5,
    ...dados
  };
  return cy.request({
    method: 'POST',
    url: `${Cypress.env('apiUrl')}/api/v1/produtos`,
    headers: {
      Authorization: `Bearer ${window.localStorage.getItem('accessToken')}`
    },
    body: payload,
    failOnStatusCode: false
  });
});

Cypress.Commands.add('registrarEntradaViaApi', (produtoId, quantidade = 100) => {
  return cy.request({
    method: 'POST',
    url: `${Cypress.env('apiUrl')}/api/v1/movimentacoes/entrada`,
    headers: {
      Authorization: `Bearer ${window.localStorage.getItem('accessToken')}`
    },
    body: { produtoId, quantidade, custoUnitario: 10, motivo: 'Setup Cypress' },
    failOnStatusCode: false
  });
});

Cypress.Commands.add('getByTestId', (selector) => {
  return cy.get(`[data-testid="${selector}"]`);
});

Cypress.Commands.add('interceptApi', (method, path, alias) => {
  cy.intercept(method, `**/api/v1/${path}**`).as(alias);
});


// ─── cypress/e2e/01_auth/login.cy.js ─────────────────────────
describe('🔐 Login e Autenticação', () => {

  beforeEach(() => { cy.visit('/login'); });

  it('deve exibir tela de login corretamente', () => {
    cy.getByTestId('login-form').should('be.visible');
    cy.getByTestId('email-input').should('be.visible');
    cy.getByTestId('password-input').should('be.visible');
    cy.getByTestId('login-button').should('be.visible');
    cy.getByTestId('forgot-password-link').should('be.visible');
    cy.title().should('contain', 'BCSoftware');
  });

  it('deve fazer login com credenciais válidas', () => {
    cy.interceptApi('GET', 'dashboard/kpis', 'getDashboard');
    cy.getByTestId('email-input').type(Cypress.env('adminEmail'));
    cy.getByTestId('password-input').type(Cypress.env('adminPassword'));
    cy.getByTestId('login-button').click();
    cy.wait('@getDashboard');
    cy.url().should('include', '/dashboard');
    cy.getByTestId('dashboard-page').should('be.visible');
  });

  it('deve exibir erro com senha incorreta', () => {
    cy.getByTestId('email-input').type('admin@bcsoftware.com');
    cy.getByTestId('password-input').type('senhaerrada');
    cy.getByTestId('login-button').click();
    cy.getByTestId('login-error').should('be.visible')
      .and('contain', 'Credenciais inválidas');
    cy.url().should('include', '/login');
  });

  it('deve validar campos obrigatórios', () => {
    cy.getByTestId('login-button').click();
    cy.getByTestId('email-error').should('be.visible');
    cy.getByTestId('password-error').should('be.visible');
  });

  it('deve navegar para recuperação de senha', () => {
    cy.getByTestId('forgot-password-link').click();
    cy.url().should('include', '/forgot-password');
  });

  it('deve redirecionar rota protegida para login', () => {
    cy.visit('/dashboard');
    cy.url().should('include', '/login');
  });

  it('deve manter sessão após reload', () => {
    cy.loginViaApi(Cypress.env('adminEmail'), Cypress.env('adminPassword'));
    cy.visit('/dashboard');
    cy.reload();
    cy.url().should('include', '/dashboard');
  });

  it('deve fazer logout e limpar sessão', () => {
    cy.loginViaApi(Cypress.env('adminEmail'), Cypress.env('adminPassword'));
    cy.visit('/dashboard');
    cy.getByTestId('user-menu').click();
    cy.getByTestId('logout-button').click();
    cy.url().should('include', '/login');
    cy.visit('/dashboard');
    cy.url().should('include', '/login');
  });
});


// ─── cypress/e2e/02_dashboard/dashboard.cy.js ────────────────
describe('📊 Dashboard Executivo', () => {

  beforeEach(() => {
    cy.loginViaApi(Cypress.env('adminEmail'), Cypress.env('adminPassword'));
    cy.visit('/dashboard');
  });

  it('deve exibir todos os KPI cards', () => {
    cy.getByTestId('kpi-total-produtos').should('be.visible');
    cy.getByTestId('kpi-produtos-ativos').should('be.visible');
    cy.getByTestId('kpi-valor-estoque').should('be.visible');
    cy.getByTestId('kpi-sem-estoque').should('be.visible');
    cy.getByTestId('kpi-abaixo-minimo').should('be.visible');
    cy.getByTestId('kpi-entradas-hoje').should('be.visible');
    cy.getByTestId('kpi-saidas-hoje').should('be.visible');
    cy.getByTestId('kpi-proximos-vencimento').should('be.visible');
  });

  it('deve exibir gráficos', () => {
    cy.getByTestId('grafico-entradas-saidas').should('be.visible');
    cy.getByTestId('grafico-curva-abc').should('be.visible');
    cy.getByTestId('grafico-estoque-categoria').should('be.visible');
  });

  it('deve filtrar por Hoje', () => {
    cy.interceptApi('GET', 'dashboard/kpis', 'kpisHoje');
    cy.getByTestId('filtro-hoje').click();
    cy.wait('@kpisHoje');
    cy.getByTestId('filtro-hoje').should('have.class', 'active');
  });

  it('deve filtrar por Mês', () => {
    cy.interceptApi('GET', 'dashboard/kpis', 'kpisMes');
    cy.getByTestId('filtro-mes').click();
    cy.wait('@kpisMes');
  });

  it('deve filtrar por período personalizado', () => {
    cy.getByTestId('filtro-personalizado').click();
    cy.getByTestId('data-inicio').type('2025-01-01');
    cy.getByTestId('data-fim').type('2025-12-31');
    cy.getByTestId('aplicar-filtro').click();
    cy.getByTestId('kpi-total-produtos').should('be.visible');
  });

  it('deve exibir tabela top 10 produtos', () => {
    cy.getByTestId('tabela-top-produtos').should('be.visible');
    cy.getByTestId('tabela-top-produtos').find('table').should('exist');
  });
});


// ─── cypress/e2e/03_produtos/produtos.cy.js ──────────────────
describe('📦 Módulo de Produtos', () => {

  let produtoId;

  beforeEach(() => {
    cy.loginViaApi(Cypress.env('adminEmail'), Cypress.env('adminPassword'));
    cy.visit('/produtos');
  });

  it('deve exibir lista de produtos com toolbar', () => {
    cy.getByTestId('produtos-lista').should('be.visible');
    cy.getByTestId('btn-novo-produto').should('be.visible');
    cy.getByTestId('campo-busca').should('be.visible');
  });

  it('deve abrir formulário de novo produto', () => {
    cy.getByTestId('btn-novo-produto').click();
    cy.url().should('include', '/produtos/novo');
    cy.getByTestId('form-produto').should('be.visible');
  });

  it('deve cadastrar produto com sucesso', () => {
    cy.interceptApi('POST', 'produtos', 'criarProduto');
    cy.getByTestId('btn-novo-produto').click();
    cy.getByTestId('campo-codigo-interno').type(`CYP${Date.now().toString().slice(-6)}`);
    cy.getByTestId('campo-nome').type('Produto E2E Cypress');
    cy.getByTestId('campo-categoria').select('Matéria-Prima');
    cy.getByTestId('campo-valor-compra').clear().type('15.00');
    cy.getByTestId('campo-valor-venda').clear().type('35.00');
    cy.getByTestId('campo-estoque-minimo').clear().type('10');
    cy.getByTestId('btn-salvar-produto').click();

    cy.wait('@criarProduto').then((interception) => {
      expect(interception.response.statusCode).to.eq(201);
      produtoId = interception.response.body.data.id;
    });
    cy.getByTestId('toast-sucesso').should('contain', 'criado');
  });

  it('deve exibir margem e markup calculados em tempo real', () => {
    cy.getByTestId('btn-novo-produto').click();
    cy.getByTestId('campo-valor-compra').clear().type('10');
    cy.getByTestId('campo-valor-venda').clear().type('20');
    cy.getByTestId('campo-margem').should('contain', '50');
    cy.getByTestId('campo-markup').should('contain', '100');
  });

  it('deve validar campos obrigatórios no formulário', () => {
    cy.getByTestId('btn-novo-produto').click();
    cy.getByTestId('btn-salvar-produto').click();
    cy.getByTestId('erro-codigo-interno').should('be.visible');
    cy.getByTestId('erro-nome').should('be.visible');
  });

  it('deve buscar produto por texto', () => {
    cy.interceptApi('GET', 'produtos', 'buscarProdutos');
    cy.getByTestId('campo-busca').type('Cypress');
    cy.wait('@buscarProdutos');
    cy.getByTestId('produtos-lista').should('be.visible');
  });

  it('deve filtrar por categoria', () => {
    cy.getByTestId('filtro-categoria').select('Matéria-Prima');
    cy.getByTestId('produtos-lista').should('be.visible');
  });

  it('deve confirmar exclusão com modal', () => {
    cy.getByTestId('produtos-lista')
      .find('[data-testid="btn-excluir"]').first().click();
    cy.getByTestId('modal-confirmacao').should('be.visible');
    cy.getByTestId('btn-confirmar').click();
    cy.getByTestId('toast-sucesso').should('contain', 'desativado');
  });
});


// ─── cypress/e2e/04_estoque/movimentacoes.cy.js ──────────────
describe('📊 Movimentações de Estoque', () => {

  let produtoId;

  before(() => {
    cy.loginViaApi(Cypress.env('adminEmail'), Cypress.env('adminPassword'));
    cy.criarProdutoViaApi({ nome: 'Produto Movimentação E2E' }).then((res) => {
      produtoId = res.body.data?.id;
    });
  });

  beforeEach(() => {
    cy.loginViaApi(Cypress.env('adminEmail'), Cypress.env('adminPassword'));
    cy.visit('/estoque/movimentacoes');
  });

  it('deve exibir tela de movimentações com ações', () => {
    cy.getByTestId('movimentacoes-page').should('be.visible');
    cy.getByTestId('btn-nova-entrada').should('be.visible');
    cy.getByTestId('btn-nova-saida').should('be.visible');
  });

  it('deve registrar entrada de estoque', () => {
    cy.interceptApi('POST', 'movimentacoes/entrada', 'entrada');
    cy.getByTestId('btn-nova-entrada').click();
    cy.getByTestId('modal-movimentacao').should('be.visible');
    cy.getByTestId('campo-produto').type('Produto Movimentação');
    cy.getByTestId('autocomplete-opcao').first().click();
    cy.getByTestId('campo-quantidade').clear().type('150');
    cy.getByTestId('campo-custo').clear().type('8.50');
    cy.getByTestId('campo-motivo').type('Compra NF-001');
    cy.getByTestId('btn-confirmar-movimentacao').click();
    cy.wait('@entrada');
    cy.getByTestId('toast-sucesso').should('contain', 'Entrada registrada');
  });

  it('deve bloquear saída maior que saldo', () => {
    cy.getByTestId('btn-nova-saida').click();
    cy.getByTestId('campo-produto').type('Produto Movimentação');
    cy.getByTestId('autocomplete-opcao').first().click();
    cy.getByTestId('campo-quantidade').clear().type('999999');
    cy.getByTestId('btn-confirmar-movimentacao').click();
    cy.getByTestId('erro-estoque-insuficiente').should('be.visible');
  });
});
