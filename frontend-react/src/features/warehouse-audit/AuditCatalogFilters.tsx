import { Button } from "@/components/ui/button";
import { useProducts } from "@/features/products/useProducts";
import { useWarehouses } from "@/features/warehouses/useWarehouses";

type Props = {
  productId: string;
  warehouseId: string;
  onProductChange: (value: string) => void;
  onWarehouseChange: (value: string) => void;
};

export function AuditCatalogFilters({
  productId,
  warehouseId,
  onProductChange,
  onWarehouseChange,
}: Props) {
  const products = useProducts();
  const warehouses = useWarehouses();

  const fields = [
    {
      id: "audit-product",
      label: "Product",
      value: productId,
      onChange: onProductChange,
      pending: products.isPending,
      error: products.isError ? products.error.message : null,
      retry: () => void products.refetch(),
      options: (products.data ?? []).map((product) => ({
        id: product.id,
        label: `${product.sku} · ${product.name}${
          product.isActive ? "" : " (inactive)"
        }`,
      })),
    },
    {
      id: "audit-warehouse",
      label: "Warehouse",
      value: warehouseId,
      onChange: onWarehouseChange,
      pending: warehouses.isPending,
      error: warehouses.isError ? warehouses.error.message : null,
      retry: () => void warehouses.refetch(),
      options: (warehouses.data ?? []).map((warehouse) => ({
        id: warehouse.id,
        label: `${warehouse.code} · ${warehouse.name}${
          warehouse.isActive ? "" : " (inactive)"
        }`,
      })),
    },
  ];

  return (
    <>
      {fields.map((field) => (
        <div key={field.id} className="min-w-0 space-y-2">
          <label htmlFor={field.id} className="text-sm font-medium">
            {field.label}
          </label>

          <select
            id={field.id}
            value={field.value}
            disabled={field.pending}
            aria-describedby={field.error ? `${field.id}-error` : undefined}
            className="min-h-11 w-full rounded-md border bg-background px-3 text-sm focus-visible:outline-2 focus-visible:outline-offset-2 disabled:opacity-50"
            onChange={(event) => field.onChange(event.target.value)}
          >
            <option value="">
              {field.pending
                ? "Loading options…"
                : `All ${field.label.toLowerCase()}s`}
            </option>

            {field.options.map((option) => (
              <option key={option.id} value={option.id}>
                {option.label}
              </option>
            ))}
          </select>

          {field.error && (
            <div className="space-y-2">
              <p
                id={`${field.id}-error`}
                role="alert"
                className="text-sm text-destructive"
              >
                {field.error}
              </p>

              <Button type="button" variant="outline" onClick={field.retry}>
                Retry {field.label.toLowerCase()} options
              </Button>
            </div>
          )}
        </div>
      ))}
    </>
  );
}
