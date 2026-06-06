'use strict';
// ============================================================
// tests/estoque/movimentacoes.test.js
// ============================================================

const { expect } = require('chai');
const { login, get, post } = require('../../helpers/api');

describe('📊 Movimentações de Estoque', () => {

  let produtoId;
  const codigoUnico = () => `MOV${Date.now().toString().slice(-8)}`;

  before(async () => {
    await login();
    const res = await post('/api/v1/produtos', {
      codigoInterno: codigoUnico(),
      nome: 'Produto Movimentação Mocha',
      categoriaId: 1,
      valorCompra: 5.00,
      valorVenda: 12.00,
      estoqueMinimo: 2
    });
    produtoId = res.body.data?.id;
    if (!produtoId) throw new Error('Falha ao criar produto base para testes de movimentação');
  });

  describe('POST /api/v1/movimentacoes/entrada', () => {

    it('deve registrar entrada e retornar saldo correto', async () => {
      const res = await post('/api/v1/movimentacoes/entrada', {
        produtoId,
        quantidade: 100,
        custoUnitario: 5.00,
        motivo: 'Compra NF-001',
        documentoRef: 'NF-001/2025'
      });

      expect(res.status).to.equal(201);
      expect(res.body.success).to.equal(true);
      expect(res.body.data.saldoPosterior).to.equal(100);
      expect(res.body.data.tipo).to.equal('entrada');
    });

    it('deve retornar saldo atualizado no endpoint de estoque', async () => {
      const res = await get(`/api/v1/estoque/${produtoId}`);
      expect(res.status).to.equal(200);
      expect(res.body.data.quantidadeAtual).to.be.greaterThanOrEqual(100);
    });

    it('deve rejeitar entrada com quantidade zero', async () => {
      const res = await post('/api/v1/movimentacoes/entrada', {
        produtoId, quantidade: 0, custoUnitario: 5
      });
      expect(res.status).to.equal(400);
    });

    it('deve rejeitar entrada com quantidade negativa', async () => {
      const res = await post('/api/v1/movimentacoes/entrada', {
        produtoId, quantidade: -10, custoUnitario: 5
      });
      expect(res.status).to.equal(400);
    });

    it('deve rejeitar entrada com custo negativo', async () => {
      const res = await post('/api/v1/movimentacoes/entrada', {
        produtoId, quantidade: 10, custoUnitario: -1
      });
      expect(res.status).to.equal(400);
    });
  });

  describe('Custo Médio Ponderado', () => {

    it('deve calcular custo médio ponderado corretamente', async () => {
      // Saldo atual: 100 un @ R$5,00 = R$500
      // Nova entrada: 50 un @ R$8,00 = R$400
      // CM esperado: (500 + 400) / 150 = R$6,00
      await post('/api/v1/movimentacoes/entrada', {
        produtoId, quantidade: 50, custoUnitario: 8.00
      });

      const res = await get(`/api/v1/estoque/${produtoId}`);
      expect(res.status).to.equal(200);
      expect(res.body.data.custoMedio).to.be.closeTo(6.00, 0.01);
      expect(res.body.data.quantidadeAtual).to.be.greaterThanOrEqual(150);
    });
  });

  describe('POST /api/v1/movimentacoes/saida', () => {

    it('deve registrar saída e reduzir saldo', async () => {
      const estoqueAntes = await get(`/api/v1/estoque/${produtoId}`);
      const saldoAntes = estoqueAntes.body.data.quantidadeAtual;

      const res = await post('/api/v1/movimentacoes/saida', {
        produtoId, quantidade: 30, motivo: 'Consumo produção'
      });

      expect(res.status).to.equal(201);
      expect(res.body.data.saldoPosterior).to.be.closeTo(saldoAntes - 30, 0.001);
    });

    it('deve bloquear saída com quantidade maior que o saldo', async () => {
      const res = await post('/api/v1/movimentacoes/saida', {
        produtoId, quantidade: 99999, motivo: 'Teste erro'
      });

      expect(res.status).to.equal(400);
      expect(res.body.error.toLowerCase()).to.include('insuficiente');
    });

    it('deve rejeitar saída com produto inexistente', async () => {
      const res = await post('/api/v1/movimentacoes/saida', {
        produtoId: '00000000-0000-0000-0000-000000000000',
        quantidade: 1, motivo: 'Teste'
      });
      expect(res.status).to.be.oneOf([400, 404]);
    });
  });

  describe('GET /api/v1/movimentacoes', () => {

    it('deve listar movimentações com paginação', async () => {
      const res = await get('/api/v1/movimentacoes?pagina=1&tamanhoPagina=10');
      expect(res.status).to.equal(200);
      expect(res.body.items).to.be.an('array');
    });

    it('deve filtrar movimentações por produto', async () => {
      const res = await get(`/api/v1/movimentacoes?produtoId=${produtoId}`);
      expect(res.status).to.equal(200);
      expect(res.body.items.length).to.be.greaterThan(0);
      res.body.items.forEach(m => expect(m.produtoId).to.equal(produtoId));
    });

    it('deve filtrar movimentações por tipo', async () => {
      const res = await get('/api/v1/movimentacoes?tipo=Entrada&tamanhoPagina=5');
      expect(res.status).to.equal(200);
      res.body.items.forEach(m =>
        expect(m.tipo.toLowerCase()).to.equal('entrada'));
    });
  });
});
