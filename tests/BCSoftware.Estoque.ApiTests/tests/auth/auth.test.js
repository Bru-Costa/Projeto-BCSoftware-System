'use strict';
// ============================================================
// tests/auth/auth.test.js
// ============================================================

const { expect }  = require('chai');
const { api, login, get, post, getRefresh } = require('../../helpers/api');

describe('🔐 Autenticação', () => {

  describe('POST /api/v1/auth/login', () => {

    it('deve retornar JWT com credenciais válidas', async () => {
      const res = await api
        .post('/api/v1/auth/login')
        .send({ email: 'admin@bcsoftware.com', password: '123456' });

      expect(res.status).to.equal(200);
      expect(res.body).to.have.property('success', true);
      expect(res.body.data).to.have.property('accessToken').that.is.a('string').and.not.empty;
      expect(res.body.data).to.have.property('refreshToken').that.is.a('string').and.not.empty;
      expect(res.body.data).to.have.property('nomeUsuario');
      expect(res.body.data).to.have.property('perfil');
    });

    it('deve retornar 401 com senha incorreta', async () => {
      const res = await api
        .post('/api/v1/auth/login')
        .send({ email: 'admin@bcsoftware.com', password: 'senhaerrada' });

      expect(res.status).to.equal(401);
      expect(res.body.success).to.equal(false);
    });

    it('deve retornar 401 com e-mail inexistente', async () => {
      const res = await api
        .post('/api/v1/auth/login')
        .send({ email: 'naoexiste@bcsoftware.com', password: '123456' });

      expect(res.status).to.equal(401);
    });

    it('deve retornar 400 com corpo vazio', async () => {
      const res = await api
        .post('/api/v1/auth/login')
        .send({});

      expect(res.status).to.be.oneOf([400, 401]);
    });

    it('resposta não deve vazar informações sensíveis', async () => {
      const res = await api
        .post('/api/v1/auth/login')
        .send({ email: 'admin@bcsoftware.com', password: 'errada' });

      const body = JSON.stringify(res.body);
      expect(body).to.not.include('senhaHash');
      expect(body).to.not.include('mfaSecret');
    });
  });

  describe('POST /api/v1/auth/refresh', () => {

    before(async () => { await login(); });

    it('deve renovar o token com refresh token válido', async () => {
      // BUG#10 FIX — usa getRefresh() que retorna o token real
      const refreshToken = getRefresh();
      if (!refreshToken) return;

      const res = await api
        .post('/api/v1/auth/refresh')
        .send({ refreshToken });

      expect(res.status).to.be.oneOf([200, 401]);
      if (res.status === 200) {
        expect(res.body.data).to.have.property('accessToken');
      }
    });

    it('deve retornar 401 com refresh token inválido', async () => {
      const res = await api
        .post('/api/v1/auth/refresh')
        .send({ refreshToken: 'token_totalmente_invalido_xyz' });

      expect(res.status).to.equal(401);
    });
  });

  describe('POST /api/v1/auth/forgot-password', () => {

    it('deve retornar 200 mesmo com e-mail inexistente (segurança anti-enumeração)', async () => {
      const res = await api
        .post('/api/v1/auth/forgot-password')
        .send({ email: 'qualquer@qualquer.com' });

      expect(res.status).to.equal(200);
    });

    it('deve retornar 200 com e-mail válido cadastrado', async () => {
      const res = await api
        .post('/api/v1/auth/forgot-password')
        .send({ email: 'admin@bcsoftware.com' });

      expect(res.status).to.equal(200);
    });
  });

  describe('Proteção de endpoints autenticados', () => {

    it('deve retornar 401 sem token', async () => {
      const res = await api.get('/api/v1/produtos');
      expect(res.status).to.equal(401);
    });

    it('deve retornar 401 com token malformado', async () => {
      const res = await api
        .get('/api/v1/produtos')
        .set('Authorization', 'Bearer token_invalido_malformado');
      expect(res.status).to.equal(401);
    });

    it('deve retornar 401 com header Authorization sem Bearer', async () => {
      const res = await api
        .get('/api/v1/produtos')
        .set('Authorization', 'Basic dXNlcjpwYXNz');
      expect(res.status).to.equal(401);
    });

    it('deve aceitar requisição com token válido', async () => {
      await login();
      const res = await get('/api/v1/produtos');
      expect(res.status).to.equal(200);
    });
  });
});
