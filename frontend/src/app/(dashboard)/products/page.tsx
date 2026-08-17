'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Badge, Card, PageIntro } from '@/components/UI';
import { ApiError } from '@/lib/api/client';
import * as productsApi from '@/lib/api/products';
import { StockStatus, type ProductResponse } from '@/types/api';

function stockLabel(status: StockStatus): string {
  switch (status) {
    case StockStatus.InStock:
      return 'In stock';
    case StockStatus.OutOfStock:
      return 'Out of stock';
    case StockStatus.Discontinued:
      return 'Discontinued';
    default:
      return 'Unknown';
  }
}

function ProductCard({ product }: { product: ProductResponse }) {
  const queryClient = useQueryClient();
  const [quantity, setQuantity] = useState(String(product.stockQuantity));
  const [status, setStatus] = useState<StockStatus>(product.stockStatus);
  const [error, setError] = useState<string | null>(null);

  const updateStockMutation = useMutation({
    mutationFn: () =>
      productsApi.updateStock(product.id, { stockQuantity: Number(quantity), stockStatus: status }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['products'] });
      setError(null);
    },
    onError: (err) => setError(err instanceof ApiError ? err.message : 'Could not update stock.'),
  });

  const dirty = Number(quantity) !== product.stockQuantity || status !== product.stockStatus;

  return (
    <Card className="product-card">
      <div className="product-image">🛍️</div>
      <div className="product-body">
        <div className="row">
          <div className="product-name">{product.name}</div>
          <Badge tone={product.stockStatus === StockStatus.InStock ? 'green' : 'red'}>
            {stockLabel(product.stockStatus)}
          </Badge>
        </div>
        <div className="product-price">৳{product.price.toLocaleString()}</div>

        <div className="row" style={{ marginTop: 12, gap: 6 }}>
          <input
            type="number"
            min="0"
            value={quantity}
            onChange={(e) => setQuantity(e.target.value)}
            style={{ width: 60, border: '1px solid #e0e3e9', borderRadius: 6, padding: '5px 6px', fontSize: 10 }}
          />
          <select
            value={status}
            onChange={(e) => setStatus(Number(e.target.value) as StockStatus)}
            style={{ flex: 1, border: '1px solid #e0e3e9', borderRadius: 6, padding: '5px 6px', fontSize: 10 }}
          >
            <option value={StockStatus.InStock}>In stock</option>
            <option value={StockStatus.OutOfStock}>Out of stock</option>
            <option value={StockStatus.Discontinued}>Discontinued</option>
          </select>
        </div>

        {error && <p style={{ fontSize: 9, color: '#b91c1c', marginTop: 6 }}>{error}</p>}

        <button
          className="btn btn-sm"
          style={{ marginTop: 8, width: '100%' }}
          disabled={!dirty || updateStockMutation.isPending}
          onClick={() => updateStockMutation.mutate()}
        >
          {updateStockMutation.isPending ? 'Updating…' : 'Update stock'}
        </button>
      </div>
    </Card>
  );
}

export default function Products() {
  const queryClient = useQueryClient();
  const [isAdding, setIsAdding] = useState(false);
  const [name, setName] = useState('');
  const [price, setPrice] = useState('');
  const [stockQuantity, setStockQuantity] = useState('1');
  const [error, setError] = useState<string | null>(null);

  const productsQuery = useQuery({
    queryKey: ['products'],
    queryFn: () => productsApi.listProducts({ page: 1, pageSize: 50 }),
  });

  const createMutation = useMutation({
    mutationFn: () =>
      productsApi.createProduct({
        name,
        price: Number(price),
        stockQuantity: Number(stockQuantity),
        negotiationEnabled: false,
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['products'] });
      setIsAdding(false);
      setName('');
      setPrice('');
      setStockQuantity('1');
      setError(null);
    },
    onError: (err) => {
      setError(err instanceof ApiError ? err.message : 'Could not create the product.');
    },
  });

  const products = productsQuery.data?.items ?? [];

  return (
    <div className="content">
      <PageIntro
        title="Products"
        description="Manage product prices, inventory and AI behavior rules."
        action={
          <button className="btn btn-primary" onClick={() => setIsAdding((v) => !v)}>
            {isAdding ? 'Cancel' : '+ Add product'}
          </button>
        }
      />

      {isAdding && (
        <Card className="card-pad" style={{ marginBottom: 16 }}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              createMutation.mutate();
            }}
            className="form-grid"
          >
            <div className="field">
              <label>Name</label>
              <input value={name} onChange={(e) => setName(e.target.value)} required />
            </div>
            <div className="field">
              <label>Price (৳)</label>
              <input
                type="number"
                step="0.01"
                min="0.01"
                value={price}
                onChange={(e) => setPrice(e.target.value)}
                required
              />
            </div>
            <div className="field">
              <label>Stock quantity</label>
              <input
                type="number"
                min="0"
                value={stockQuantity}
                onChange={(e) => setStockQuantity(e.target.value)}
                required
              />
            </div>
            <div style={{ display: 'flex', alignItems: 'flex-end' }}>
              <button type="submit" className="btn btn-primary" disabled={createMutation.isPending}>
                {createMutation.isPending ? 'Adding…' : 'Add product'}
              </button>
            </div>
          </form>
          {error && <div className="alert" style={{ marginTop: 10, color: '#b91c1c' }}>{error}</div>}
        </Card>
      )}

      {productsQuery.isLoading && <p className="muted">Loading products…</p>}

      {!productsQuery.isLoading && products.length === 0 && (
        <div className="empty">
          <strong>No products yet</strong>
          Add your first product to start using marketing, negotiation, and restock.
        </div>
      )}

      <div className="product-grid">
        {products.map((p) => (
          <ProductCard product={p} key={p.id} />
        ))}
      </div>
    </div>
  );
}
