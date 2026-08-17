import { apiFetch } from '@/lib/api/client';
import type {
  CreateProductRequest,
  PagedResult,
  ProductResponse,
  StockStatus,
  UpdateProductRequest,
  UpdateStockRequest,
} from '@/types/api';

const BASE = '/api/products';

export function listProducts(params: {
  page?: number;
  pageSize?: number;
  stockStatus?: StockStatus;
  search?: string;
}): Promise<PagedResult<ProductResponse>> {
  return apiFetch<PagedResult<ProductResponse>>(BASE, { query: params });
}

export function getProduct(id: string): Promise<ProductResponse> {
  return apiFetch<ProductResponse>(`${BASE}/${id}`);
}

export function createProduct(request: CreateProductRequest): Promise<ProductResponse> {
  return apiFetch<ProductResponse>(BASE, { method: 'POST', body: request });
}

export function updateProduct(id: string, request: UpdateProductRequest): Promise<ProductResponse> {
  return apiFetch<ProductResponse>(`${BASE}/${id}`, { method: 'PUT', body: request });
}

export function updateStock(id: string, request: UpdateStockRequest): Promise<ProductResponse> {
  return apiFetch<ProductResponse>(`${BASE}/${id}/stock`, { method: 'PATCH', body: request });
}

export function deleteProduct(id: string): Promise<void> {
  return apiFetch<void>(`${BASE}/${id}`, { method: 'DELETE' });
}
