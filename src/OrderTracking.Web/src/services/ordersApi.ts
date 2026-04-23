// =============================================================================
// ordersApi.ts — Cliente HTTP dos endpoints de pedidos.
// -----------------------------------------------------------------------------
// Centraliza as chamadas à API (axios) para o recurso "/orders". Cada função
// corresponde a um endpoint do OrdersController do backend:
//   - createOrder  -> POST   /orders   (enfileira um pedido; resposta 202)
//   - listOrders   -> GET    /orders   (listagem paginada já persistida)
// Importância: isola o frontend da URL base e dos headers; se o contrato da
// API mudar, apenas este arquivo precisa ser ajustado.
// =============================================================================

import axios from 'axios'
import type { CreateOrderRequest, EnqueueResponse, PagedOrders } from '../types/order'

// URL base da API. Em dev vem do .env (VITE_API_URL); no Docker é injetada
// pela imagem do Nginx/Vite. Default aponta para a API rodando localmente.
const baseURL = import.meta.env.VITE_API_URL ?? 'http://localhost:5000'

// Cliente axios compartilhado. validateStatus < 500 permite tratar 4xx no
// componente (ex.: exibir a mensagem de erro da API sem cair no catch).
const client = axios.create({
  baseURL,
  headers: { 'Content-Type': 'application/json' },
  validateStatus: (s) => s < 500,
})

// POST /orders — envia o pedido para a fila.
// O X-Correlation-Id é gerado aqui para casar os logs do front com os da API
// e com a mensagem consumida pelo Worker (rastreabilidade ponta a ponta).
export async function createOrder(body: CreateOrderRequest) {
  return client.post<EnqueueResponse>('/orders', body, {
    headers: { 'X-Correlation-Id': crypto.randomUUID() },
  })
}

// GET /orders — listagem paginada dos pedidos já persistidos pelo Worker.
export async function listOrders(page = 1, pageSize = 20) {
  return client.get<PagedOrders>('/orders', { params: { page, pageSize } })
}
