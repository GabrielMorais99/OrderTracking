// =============================================================================
// App.tsx — Componente raiz do frontend React.
// -----------------------------------------------------------------------------
// Tela única que:
//   1) Envia novos pedidos para a API (POST /orders) — resposta 202.
//   2) Lista pedidos já persistidos pelo Worker (GET /orders).
// Importância: é a jornada ponta-a-ponta que prova o contrato assíncrono do
// sistema — o usuário envia, a API enfileira, o Worker persiste e o front
// lista depois. A base da API vem de VITE_API_URL (default http://localhost:5000).
// =============================================================================

import { useCallback, useEffect, useState } from 'react'
import './App.css'
import { createOrder, listOrders } from './services/ordersApi'
import type { CreateOrderRequest, OrderDto, PagedOrders } from './types/order'
import { AxiosError } from 'axios'

function App() {
  // Estado do formulário de criação. O Id é gerado no cliente para servir
  // como chave de idempotência quando a mensagem chega no Worker.
  const [form, setForm] = useState<CreateOrderRequest>({
    id: crypto.randomUUID(),
    cliente: '',
    valor: 0,
    dataPedido: new Date().toISOString().slice(0, 16),
  })
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)
  const [list, setList] = useState<PagedOrders | null>(null)

  // Carrega a listagem paginada a partir da API.
  // useCallback estabiliza a referência para o useEffect abaixo.
  const load = useCallback(async () => {
    setError(null)
    try {
      const { data, status } = await listOrders(1, 50)
      if (status === 200) setList(data)
      else setError('Não foi possível listar os pedidos.')
    } catch (e) {
      setError(errMsg(e))
    }
  }, [])

  // Busca inicial de pedidos assim que o componente monta.
  useEffect(() => {
    void load()
  }, [load])

  // Submissão do formulário: envia o pedido e, em caso de sucesso (202),
  // limpa o formulário, gera novo Id e recarrega a lista.
  async function onSubmit(e: React.FormEvent) {
    e.preventDefault()
    setMessage(null)
    setError(null)
    setLoading(true)
    try {
      const body: CreateOrderRequest = {
        ...form,
        dataPedido: new Date(form.dataPedido).toISOString(),
      }
      const { data, status } = await createOrder(body)
      if (status === 202) {
        setMessage(data.message)
        setForm((f) => ({ ...f, id: crypto.randomUUID(), cliente: '', valor: 0 }))
        await load()
      } else {
        const d = data as { message?: string; error?: string }
        setError(d?.message ?? d?.error ?? 'Falha ao enviar o pedido.')
      }
    } catch (e) {
      setError(errMsg(e))
    } finally {
      setLoading(false)
    }
  }

  return (
    <div className="app">
      {/* Cabeçalho: título traduzido e endereços úteis para a demo */}
      <header>
        <h1>Rastreamento de Pedidos</h1>
        <p>Frontend em <code>localhost:3000</code> — API:{' '}
          <code>{import.meta.env.VITE_API_URL ?? 'http://localhost:5000'}</code>
        </p>
      </header>

      {/* Cartão 1: formulário para enfileirar um novo pedido (POST /orders) */}
      <section className="card">
        <h2>Novo pedido</h2>
        <form onSubmit={onSubmit}>
          <label>
            Id
            <input
              value={form.id}
              onChange={(e) => setForm((f) => ({ ...f, id: e.target.value }))}
            />
          </label>
          <label>
            Cliente
            <input
              value={form.cliente}
              onChange={(e) => setForm((f) => ({ ...f, cliente: e.target.value }))}
              required
            />
          </label>
          <label>
            Valor
            <input
              type="number"
              step="0.01"
              min="0.01"
              value={form.valor || ''}
              onChange={(e) =>
                setForm((f) => ({ ...f, valor: parseFloat(e.target.value) || 0 }))
              }
            />
          </label>
          <label>
            Data do pedido
            <input
              type="datetime-local"
              value={form.dataPedido}
              onChange={(e) => setForm((f) => ({ ...f, dataPedido: e.target.value }))}
            />
          </label>
          <button type="submit" disabled={loading}>
            {loading ? 'Enviando…' : 'Enfileirar pedido (POST)'}
          </button>
        </form>
        {message && <p className="ok">{message}</p>}
        {error && <p className="err">{error}</p>}
      </section>

      {/* Cartão 2: listagem dos pedidos já persistidos pelo Worker */}
      <section className="card">
        <div className="row">
          <h2>Pedidos</h2>
          <button type="button" onClick={() => void load()}>
            Atualizar
          </button>
        </div>
        {list && <OrdersTable items={list.items} total={list.totalCount} />}
      </section>
    </div>
  )
}

// Tabela de exibição dos pedidos retornados pelo GET /orders.
function OrdersTable({ items, total }: { items: OrderDto[]; total: number }) {
  if (items.length === 0) {
    return <p>Nenhum pedido ainda. Envie um POST e aguarde o worker persistir no SQL.</p>
  }
  return (
    <>
      <p className="muted">Total: {total}</p>
      <table>
        <thead>
          <tr>
            <th>Id</th>
            <th>Cliente</th>
            <th>Valor</th>
            <th>Data</th>
          </tr>
        </thead>
        <tbody>
          {items.map((o) => (
            <tr key={o.id}>
              <td className="mono">{o.id}</td>
              <td>{o.cliente}</td>
              <td>{o.valor.toFixed(2)}</td>
              <td>{new Date(o.dataPedido).toLocaleString()}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </>
  )
}

// Normaliza mensagens de erro vindas do axios ou de exceções genéricas.
function errMsg(e: unknown): string {
  if (e instanceof AxiosError) {
    return e.response?.data?.message ?? e.message
  }
  if (e instanceof Error) return e.message
  return 'Erro desconhecido'
}

export default App
