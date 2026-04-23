export type CreateOrderRequest = {
  id: string
  cliente: string
  valor: number
  dataPedido: string
}

export type EnqueueResponse = {
  orderId: string
  correlationId: string
  message: string
}

export type OrderDto = {
  id: string
  cliente: string
  valor: number
  dataPedido: string
  createdAt: string
  updatedAt: string
  status: string
}

export type PagedOrders = {
  items: OrderDto[]
  page: number
  pageSize: number
  totalCount: number
}
