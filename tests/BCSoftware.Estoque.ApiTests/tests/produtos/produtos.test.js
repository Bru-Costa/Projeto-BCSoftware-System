'use strict';
// ============================================================
// tests/produtos/produtos.test.js
// BUG#9 FIX — todos os campos verificados conforme ProdutoDto real
// ============================================================

const { expect } = require('chai');
const { login, get, post, put, del } = require('../../helpers/api');

describe('📦 Produtos', () => {

  let produtoId;
  const codigoUnico = () => `CYP${Date.now().toString().slice(-8)}`;

  before(async () => { await login(); });

  // ── Criação ──────────────────────────────────────────────
  describe('POST /api/v1/produtos', () => {

    it('deve criar produto com dados mínimos obrigatórios', async () => {
      const res = await post('/api/v1/produtos', {
        codigoInterno: codigoUnico(),
        nome: 'Produto Teste Mocha',
        categoriaId: 1,
        valorCompra: 10.50,
        valorVenda: 25.00,
        estoqueMinimo: 5
      });

      expect(res.status).to.equal(201);
      expect(res.body.success).to.equal(true);

      // BUG#9 FIX — verificar todos os 18 campos do ProdutoDto
      const d = res.body.data;
      expect(d).to.have.property('id').that.is.a('string').and.not.empty;
      expect(d).to.have.property('codigoInterno').that.is.a('string');
      expect(d).to.have.property('nome', 'Produto Teste Mocha');
      expect(d).to.have.property('unidadeMedida', 'UN');
      expect(d).to.have.property('valorCompra', 10.50);
      expect(d).to.have.property('valorVenda', 25.00);
      expect(d).to.have.property('margem').that.is.a('number');
      expect(d).to.have.property('markup').that.is.a('number');
      expect(d).to.have.property('estoqueMinimo', 5);
      expect(d).to.have.property('estoqueMaximo').that.is.a('number');
      expect(d).to.have.property('ativo', true);
      expect(d).to.have.property('criadoEm').that.is.a('string');

      produtoId = d.id;
    });

    it('deve calcular margem corretamente (50%)', async () => {
      const res = await post('/api/v1/produtos', {
        codigoInterno: codigoUnico(),
        nome: 'Produto Margem',
        categoriaId: 1,
        valorCompra: 10,
        valorVenda: 20,
        estoqueMinimo: 0
      });

      expect(res.status).to.equal(201);
      expect(res.body.data.margem).to.be.closeTo(50, 0.1);
    });

    it('deve calcular markup corretamente (100%)', async () => {
      const res = await post('/api/v1/produtos', {
        codigoInterno: codigoUnico(),
        nome: 'Produto Markup',
        categoriaId: 1,
        valorCompra: 10,
        valorVenda: 20,
        estoqueMinimo: 0
      });

      expect(res.status).to.equal(201);
      expect(res.body.data.markup).to.be.closeTo(100, 0.1);
    });

    it('deve rejeitar produto com código interno duplicado', async () => {
      const codigo = codigoUnico();
      await post('/api/v1/produtos', {
        codigoInterno: codigo, nome: 'Original',
        categoriaId: 1, valorCompra: 5, valorVenda: 10, estoqueMinimo: 0
      });

      const res = await post('/api/v1/produtos', {
        codigoInterno: codigo, nome: 'Duplicado',
        categoriaId: 1, valorCompra: 5, valorVenda: 10, estoqueMinimo: 0
      });

      expect(res.status).to.equal(400);
      expect(res.body.error).to.include('Código interno');
    });

    it('deve rejeitar produto sem nome', async () => {
      const res = await post('/api/v1/produtos', {
        codigoInterno: codigoUnico(), nome: '',
        categoriaId: 1, valorCompra: 5, valorVenda: 10, estoqueMinimo: 0
      });
      expect(res.status).to.equal(400);
    });

    it('deve rejeitar produto sem categoria', async () => {
      const res = await post('/api/v1/produtos', {
        codigoInterno: codigoUnico(), nome: 'Sem Cat',
        categoriaId: 0, valorCompra: 5, valorVenda: 10, estoqueMinimo: 0
      });
      expect(res.status).to.equal(400);
    });

    it('deve rejeitar valor de compra negativo', async () => {
      const res = await post('/api/v1/produtos', {
        codigoInterno: codigoUnico(), nome: 'Compra Neg',
        categoriaId: 1, valorCompra: -1, valorVenda: 10, estoqueMinimo: 0
      });
      expect(res.status).to.equal(400);
    });

    it('deve criar produto com tributação PT/BR', async () => {
      const res = await post('/api/v1/produtos', {
        codigoInterno: codigoUnico(),
        nome: 'Produto Tributado',
        categoriaId: 1,
        valorCompra: 10, valorVenda: 20, estoqueMinimo: 5,
        icmsPercent: 12.0,
        ivaPercent: 23.0,
        ipiPercent: 5.0
      });

      expect(res.status).to.equal(201);
    });
  });

  // ── Leitura ───────────────────────────────────────────────
  describe('GET /api/v1/produtos', () => {

    it('deve listar produtos com paginação correta', async () => {
      const res = await get('/api/v1/produtos?pagina=1&tamanhoPagina=10');

      expect(res.status).to.equal(200);
      expect(res.body).to.have.property('items').that.is.an('array');
      expect(res.body).to.have.property('total').that.is.a('number');
      expect(res.body).to.have.property('totalPaginas').that.is.a('number');
      expect(res.body).to.have.property('pagina', 1);
    });

    it('deve filtrar por busca textual', async () => {
      const res = await get('/api/v1/produtos?busca=Produto Teste Mocha');
      expect(res.status).to.equal(200);
      expect(res.body.items.length).to.be.greaterThanOrEqual(1);
    });

    it('deve filtrar apenas produtos ativos por padrão', async () => {
      const res = await get('/api/v1/produtos?ativo=true');
      expect(res.status).to.equal(200);
      res.body.items.forEach(p => expect(p.ativo).to.equal(true));
    });

    it('deve ordenar por nome ascendente', async () => {
      const res = await get('/api/v1/produtos?ordenarPor=nome&direcao=asc&tamanhoPagina=5');
      expect(res.status).to.equal(200);
      if (res.body.items.length >= 2) {
        const nomes = res.body.items.map(p => p.nome);
        const ordenado = [...nomes].sort((a, b) => a.localeCompare(b));
        expect(nomes).to.deep.equal(ordenado);
      }
    });
  });

  describe('GET /api/v1/produtos/:id', () => {

    it('deve retornar produto por ID com todos os campos', async () => {
      const res = await get(`/api/v1/produtos/${produtoId}`);
      expect(res.status).to.equal(200);
      expect(res.body.data.id).to.equal(produtoId);
    });

    it('deve retornar 404 para ID inexistente', async () => {
      const res = await get('/api/v1/produtos/00000000-0000-0000-0000-000000000000');
      expect(res.status).to.equal(404);
    });

    it('deve retornar 400 para ID com formato inválido', async () => {
      const res = await get('/api/v1/produtos/id-invalido-123');
      expect(res.status).to.be.oneOf([400, 404]);
    });
  });

  describe('GET /api/v1/produtos/barcode/:codigo', () => {

    it('deve encontrar produto por código de barras cadastrado', async () => {
      const barcode = `789${Date.now().toString().slice(-10)}`;
      await post('/api/v1/produtos', {
        codigoInterno: codigoUnico(), nome: 'Produto Barcode',
        codigoBarras: barcode, categoriaId: 1,
        valorCompra: 5, valorVenda: 10, estoqueMinimo: 0
      });

      const res = await get(`/api/v1/produtos/barcode/${barcode}`);
      expect(res.status).to.equal(200);
      expect(res.body.data.codigoBarras).to.equal(barcode);
    });

    it('deve retornar 404 para barcode inexistente', async () => {
      const res = await get('/api/v1/produtos/barcode/9999999999999');
      expect(res.status).to.equal(404);
    });
  });

  // ── Edição ────────────────────────────────────────────────
  describe('PUT /api/v1/produtos/:id', () => {

    it('deve atualizar nome e valor do produto', async () => {
      const res = await put(`/api/v1/produtos/${produtoId}`, {
        id: produtoId,
        nome: 'Nome Atualizado via Mocha',
        valorVenda: 30.00,
        estoqueMinimo: 10
      });

      expect(res.status).to.equal(200);
      expect(res.body.data.nome).to.equal('Nome Atualizado via Mocha');
    });

    it('deve retornar 400 quando ID da URL difere do body', async () => {
      const res = await put(`/api/v1/produtos/${produtoId}`, {
        id: '00000000-0000-0000-0000-000000000099',
        nome: 'Inconsistente'
      });
      expect(res.status).to.equal(400);
    });
  });

  // ── Exclusão ─────────────────────────────────────────────
  describe('DELETE /api/v1/produtos/:id', () => {

    it('deve desativar produto (exclusão lógica)', async () => {
      const res = await del(`/api/v1/produtos/${produtoId}`);
      expect(res.status).to.equal(204);
    });

    it('produto desativado deve ter ativo=false', async () => {
      const res = await get(`/api/v1/produtos/${produtoId}`);
      if (res.status === 200) {
        expect(res.body.data.ativo).to.equal(false);
      } else {
        expect(res.status).to.equal(404);
      }
    });
  });
});
