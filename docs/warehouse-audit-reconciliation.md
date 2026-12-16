# Task 33 — Warehouse Audit & Reconciliation

Completed and reviewed on 2026-12-16. This feature supports read-only
investigation using existing inventory, movement, reservation and transfer
records. It introduces no second stock ledger and performs no balance repairs.

## Delivered capabilities

- Paginated movement history with product, warehouse, movement-type and date
  filters, ordered by occurrence time descending and movement ID descending.
- Actor IDs and structured source references for future stock movements.
- Permission-aware navigation to goods-receipt purchase orders, transfers,
  reservation fulfillments and stock-count adjustments.
- Current on-hand, reserved and available inventory balances.
- Comparison of the reserved balance with the sum of active reservation quantities.
- Recorded movement counts and signed quantity totals, explicitly distinguished
  from a verified expected stock balance.
- Paginated outstanding transfer lines, filterable by product and either source
  or destination warehouse. In-transit quantity is dispatched minus received.
- React loading, empty and error states, filter reset, pagination, responsive
  cards and keyboard-accessible controls.

## Endpoints and authorization

| Endpoint | Required policy |
| --- | --- |
| `GET /api/inventory/movements` | `Inventory.Read` |
| `GET /api/inventory/reconciliation` | `Inventory.Read` |
| `GET /api/inventory/outstanding-transfers` | `Transfers.Read` |

All three endpoints use Application queries, DTOs, cancellation tokens and
existing ProblemDetails handling. Pagination defaults to page 1 with 20 items;
page sizes are limited to 100 and invalid identifiers and offsets are rejected.
Linked source endpoints enforce their own existing permissions. Hiding a link
in React does not replace backend authorization.

Movement date filters use an inclusive UTC lower bound and exclusive UTC upper
bound. The interface converts selected local calendar dates to these boundaries;
the selected end date includes that whole local day.

## Attribution and persistence

Migration `20261216102038_AddStockMovementAttribution` adds nullable actor and
source identifiers, restrictive source foreign keys, indexes and check
constraints. It was applied to the local development database and the EF tools
reported no pending model changes afterward.

New manual receipts record the authenticated actor. Goods receipts, transfer
dispatches and receipts, reservation fulfillments and stock-count adjustments
propagate their recorded actors and source identifiers through Inventory domain
operations. Check constraints restrict empty IDs, incompatible movement types
and conflicting source references. Domain entities remain independent of EF
Core, Identity implementation classes and HTTP.

## Interpretation and limitations

- Historical attribution is not fabricated or backfilled from reason text.
  Missing actors and source IDs remain unknown. A stock-count applying actor
  can be projected through its existing structured relationship when recorded.
- Actor values are identifiers, not historical employee-name snapshots. Movement
  product and warehouse labels come from current catalog records; outstanding
  transfer labels come from transfer snapshots.
- No trusted opening balance or complete-history marker exists. Movement totals
  cannot prove an expected physical balance, even when they match current stock.
  Movement-history evidence therefore remains `InsufficientEvidence`; no running
  stock balance is presented.
- Reservation `Match` means the stored reserved quantity equals the active
  reservation total in the query result. `Mismatch` identifies disagreement
  between those records, not a confirmed physical-stock shortage or its cause.
  Available quantity is on-hand minus reserved; reservations do not themselves
  remove physical stock.
- In-transit stock is separate from warehouse on-hand inventory. Outstanding
  transfers include only dispatched or partially received transfers with a
  positive outstanding line quantity, including destinations without an
  inventory balance. Fully received lines disappear from this view.
- Reconciliation balances and correlated aggregates are projected in one SQL
  result statement to avoid independently reading each component. This design
  relies on PostgreSQL statement-snapshot behavior; actual snapshot consistency
  has not been verified by PostgreSQL integration tests.
- Pagination counts and page results use separate statements. Concurrent changes
  can make metadata differ from the returned page; offset pagination can also
  shift between requests. Stable ordering does not provide a frozen snapshot,
  and movement-ID tie breaking does not establish causal order.
- Foreign keys and source checks do not independently prove every source's
  product, warehouse and quantity correspondence. Existing domain and Application
  coordination remains responsible for creating the correct movement.
- These audit views do not establish a new durable notification or replay
  mechanism. Reload or refetch to verify changes made in another workflow;
  no new SignalR events, jobs or transactional outbox were added.
- No automatic repairs, historical completeness backfill, exports, deployment
  configuration or new stock ledger were introduced.

## Verification

Latest full backend run: **3,134 passed, 0 failed, 0 skipped**:

| Test project | Passed |
| --- | ---: |
| API | 1,102 |
| Application | 964 |
| Domain | 750 |
| Infrastructure | 318 |

Tests cover validation, permissions, source and actor propagation, replay
behavior, calculations, evidence limitations, API contracts, EF mapping and SQL
translation/projection. Synthetic result readers and simulated updates do not
execute PostgreSQL SQL or prove live transaction/concurrency guarantees.

React build and lint passed. The existing Vite chunk-size warning remains
non-blocking. The backend build retains two existing nullable warnings in
`StockReservationModelTests.cs`.

Manual interface checks confirmed source navigation, audit/reconciliation
filters, Viewer read access, keyboard navigation and narrow-screen layout.
Outstanding transfer verification used a 5-unit dispatch: receiving 2 units
left 3 in transit; receiving the remaining 3 removed the line and completed the
transfer. PostgreSQL integration, automated frontend and Identity account-service
tests remain deferred by agreement. Manual local checks do not replace those
deferred tests.

Task 33 completes the planned feature scope of Milestone 3 — Advanced Warehouse
Operations. Git staging, committing and pushing remain separate actions requiring
the user's instruction.
