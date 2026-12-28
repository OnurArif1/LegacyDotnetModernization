export interface User {
  userName: string
  displayName: string
  role: 'Admin' | 'Staff'
}

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalPages: number
  totalCount: number
}

export interface ProductListItem {
  id: number
  sku: string
  name: string
  category: string
  unitPrice: number
  stockQuantity: number
}

export interface Product extends ProductListItem {
  rowVersion: string
}

export type OrderStatus = 'Active' | 'Cancelled'

export interface OrderListItem {
  id: number
  customerName: string
  status: OrderStatus
  totalAmount: number
  createdAt: string
  createdBy: string
  itemCount: number
}

export interface Order {
  id: number
  customerName: string
  status: OrderStatus
  totalAmount: number
  createdAt: string
  createdBy: string
  cancelledAt: string | null
  cancelledBy: string | null
  items: OrderItem[]
}

export interface OrderItem {
  productId: number
  sku: string
  productName: string
  quantity: number
  unitPrice: number
}
