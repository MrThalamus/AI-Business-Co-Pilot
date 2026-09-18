'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Trash2 } from 'lucide-react';
import { useState } from 'react';
import { Badge, Card, PageIntro } from '@/components/UI';
import { ApiError } from '@/lib/api/client';
import { useAuth } from '@/lib/auth/AuthProvider';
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
  const { business } = useAuth();
  const isPro = business?.planTier === 'Pro';
  const queryClient = useQueryClient();
  const [quantity, setQuantity] = useState(String(product.stockQuantity));
  const [status, setStatus] = useState<StockStatus>(product.stockStatus);
  const [error, setError] = useState<string | null>(null);

  const [negotiationEnabled, setNegotiationEnabled] = useState(product.negotiationEnabled);
  const [priceFloor, setPriceFloor] = useState(product.priceFloor === null ? '' : String(product.priceFloor));
  const [maxDiscountPercent, setMaxDiscountPercent] = useState(
    product.maxDiscountPercent === null ? '' : String(product.maxDiscountPercent),
  );
  const [negotiationError, setNegotiationError] = useState<string | null>(null);

  const updateStockMutation = useMutation({
    mutationFn: () =>
      productsApi.updateStock(product.id, { stockQuantity: Number(quantity), stockStatus: status }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['products'] });
      setError(null);
    },
    onError: (err) => setError(err instanceof ApiError ? err.message : 'Could not update stock.'),
  });

  const deleteMutation = useMutation({
    mutationFn: () => productsApi.deleteProduct(product.id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['products'] });
    },
    onError: (err) =>
      setError(err instanceof ApiError ? err.message : 'Could not delete this product.'),
  });

  const dirty = Number(quantity) !== product.stockQuantity || status !== product.stockStatus;

  const updateNegotiationMutation = useMutation({
    mutationFn: () =>
      productsApi.updateProduct(product.id, {
        name: product.name,
        description: product.description,
        sku: product.sku,
        primaryImageUrl: product.primaryImageUrl,
        price: product.price,
        priceFloor: priceFloor === '' ? null : Number(priceFloor),
        maxDiscountPercent: maxDiscountPercent === '' ? null : Number(maxDiscountPercent),
        negotiationEnabled,
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['products'] });
      setNegotiationError(null);
    },
    onError: (err) =>
      setNegotiationError(err instanceof ApiError ? err.message : 'Could not update negotiation settings.'),
  });

  const negotiationDirty =
    negotiationEnabled !== product.negotiationEnabled
    || priceFloor !== (product.priceFloor === null ? '' : String(product.priceFloor))
    || maxDiscountPercent !== (product.maxDiscountPercent === null ? '' : String(product.maxDiscountPercent));

  return (
    <Card className="product-card">
      <div className="product-image">🛍️</div>
      <div className="product-body">
        <div className="row" style={{ alignItems: 'center' }}>
          <div className="product-name">{product.name}</div>
          <div className="row" style={{ gap: 6, alignItems: 'center' }}>
            <Badge tone={product.stockStatus === StockStatus.InStock ? 'green' : 'red'}>
              {stockLabel(product.stockStatus)}
            </Badge>
            <button
              type="button"
              title="Delete product"
              aria-label="Delete product"
              disabled={deleteMutation.isPending}
              onClick={() => {
                if (window.confirm(`Delete "${product.name}" permanently? This cannot be undone.`)) {
                  deleteMutation.mutate();
                }
              }}
              style={{
                border: 'none',
                background: 'transparent',
                cursor: 'pointer',
                padding: 4,
                borderRadius: 6,
                color: '#b7bcc9',
                display: 'flex',
              }}
              onMouseEnter={(e) => {
                e.currentTarget.style.color = '#d65353';
                e.currentTarget.style.background = '#fff0ef';
              }}
              onMouseLeave={(e) => {
                e.currentTarget.style.color = '#b7bcc9';
                e.currentTarget.style.background = 'transparent';
              }}
            >
              <Trash2 size={13} />
            </button>
          </div>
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

        <div style={{ marginTop: 14, paddingTop: 12, borderTop: '1px solid #eef0f5' }}>
          <div className="row" style={{ alignItems: 'center' }}>
            <span style={{ fontSize: 10, fontWeight: 700, color: '#31374a' }}>AI negotiation</span>
            {isPro ? (
              <button
                type="button"
                aria-pressed={negotiationEnabled}
                className={`switch ${negotiationEnabled ? 'on' : ''}`}
                style={{ border: 'none', cursor: 'pointer', padding: 3 }}
                onClick={() => setNegotiationEnabled((v) => !v)}
              >
                <span />
              </button>
            ) : (
              <Badge tone="blue">PRO</Badge>
            )}
          </div>

          {!isPro && (
            <p style={{ fontSize: 9, color: '#8d95a5', marginTop: 6 }}>
              Upgrade to Pro to let AI bargain on this product within a floor you set.
            </p>
          )}

          {isPro && negotiationEnabled && (
            <div className="row" style={{ marginTop: 8, gap: 6 }}>
              <div style={{ flex: 1 }}>
                <label style={{ fontSize: 9, color: '#8d95a5' }}>Floor (৳)</label>
                <input
                  type="number"
                  min="0"
                  step="0.01"
                  placeholder="e.g. 4000"
                  value={priceFloor}
                  onChange={(e) => setPriceFloor(e.target.value)}
                  style={{ width: '100%', border: '1px solid #e0e3e9', borderRadius: 6, padding: '5px 6px', fontSize: 10 }}
                />
              </div>
              <div style={{ flex: 1 }}>
                <label style={{ fontSize: 9, color: '#8d95a5' }}>Max discount (%)</label>
                <input
                  type="number"
                  min="0"
                  max="100"
                  placeholder="e.g. 20"
                  value={maxDiscountPercent}
                  onChange={(e) => setMaxDiscountPercent(e.target.value)}
                  style={{ width: '100%', border: '1px solid #e0e3e9', borderRadius: 6, padding: '5px 6px', fontSize: 10 }}
                />
              </div>
            </div>
          )}

          {isPro && product.negotiationEnabled && product.effectiveFloor !== null && (
            <p style={{ fontSize: 9, color: '#8d95a5', marginTop: 6 }}>
              Currently enforced floor: ৳{product.effectiveFloor.toLocaleString()}
            </p>
          )}

          {negotiationError && <p style={{ fontSize: 9, color: '#b91c1c', marginTop: 6 }}>{negotiationError}</p>}

          {isPro && (
          <button
            className="btn btn-sm"
            style={{ marginTop: 8, width: '100%' }}
            disabled={!negotiationDirty || updateNegotiationMutation.isPending}
            onClick={() => updateNegotiationMutation.mutate()}
          >
            {updateNegotiationMutation.isPending ? 'Saving…' : 'Save negotiation settings'}
          </button>
          )}
        </div>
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
