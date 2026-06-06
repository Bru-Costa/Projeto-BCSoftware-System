// ============================================================
// helpers/api.js — BUG#4 FIX
// Helper compartilhado extraído como módulo separado real
// ============================================================

'use strict';

const request = require('supertest');
require('dotenv').config();

const BASE_URL = process.env.API_URL || 'http://localhost:5000';
const api = request(BASE_URL);

let _authToken = null;
let _refreshToken = null;

/**
 * Realiza login e armazena tokens para uso nos testes
 */
const login = async (
  email = process.env.ADMIN_EMAIL || 'admin@bcsoftware.com',
  password = process.env.ADMIN_PASSWORD || '123456'
) => {
  const res = await api
    .post('/api/v1/auth/login')
    .set('Content-Type', 'application/json')
    .send({ email, password });

  if (res.status === 200 && res.body?.data) {
    _authToken    = res.body.data.accessToken;
    _refreshToken = res.body.data.refreshToken;
    // BUG#10 FIX — atribuir ao global para acesso entre describes
    global._authToken    = _authToken;
    global._refreshToken = _refreshToken;
  }
  return res;
};

const authHeader = () => ({
  Authorization: `Bearer ${_authToken || global._authToken || ''}`,
  'Content-Type': 'application/json'
});

const get    = (path)        => api.get(path).set(authHeader());
const post   = (path, body)  => api.post(path).set(authHeader()).send(body);
const put    = (path, body)  => api.put(path).set(authHeader()).send(body);
const del    = (path)        => api.delete(path).set(authHeader());
const patch  = (path, body)  => api.patch(path).set(authHeader()).send(body);

const getToken    = () => _authToken;
const getRefresh  = () => _refreshToken;

module.exports = {
  api,
  BASE_URL,
  login,
  authHeader,
  get,
  post,
  put,
  del,
  patch,
  getToken,
  getRefresh
};
