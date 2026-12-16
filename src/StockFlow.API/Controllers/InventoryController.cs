using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.API.Contracts.Inventory;
using StockFlow.Application.Authorization;
using StockFlow.Application.Inventory.GetInventory;
using StockFlow.Application.Inventory.GetInventoryMovements;
using StockFlow.Application.Inventory.ReceiveStock;
using StockFlow.Application.Inventory.Reconciliation.GetInventoryReconciliation;
using StockFlow.Application.Inventory.Reconciliation.GetOutstandingTransfers;

namespace StockFlow.API.Controllers
{
    [Route("api/inventory")]
    [ApiController]
    public sealed class InventoryController : ControllerBase
    {
        private readonly ReceiveStockCommandHandler _handler;
        private readonly GetInventoryQueryHandler _queryHandler;
        private readonly GetInventoryMovementsQueryHandler _movementQueryHandler;
        private readonly GetInventoryReconciliationQueryHandler _reconciliationHandler;
        private readonly GetOutstandingTransfersQueryHandler _outstandingTransferHandler;

        public InventoryController(
            ReceiveStockCommandHandler handler,
            GetInventoryQueryHandler queryHandler,
            GetInventoryMovementsQueryHandler movementQueryHandler,
            GetInventoryReconciliationQueryHandler reconciliationHandler,
            GetOutstandingTransfersQueryHandler outstandingTransferHandler)
        {
            ArgumentNullException.ThrowIfNull(handler);
            ArgumentNullException.ThrowIfNull(queryHandler);
            ArgumentNullException.ThrowIfNull(movementQueryHandler);
            ArgumentNullException.ThrowIfNull(reconciliationHandler);
            ArgumentNullException.ThrowIfNull(outstandingTransferHandler);

            _handler = handler;
            _queryHandler = queryHandler;
            _movementQueryHandler = movementQueryHandler;
            _reconciliationHandler = reconciliationHandler;
            _outstandingTransferHandler = outstandingTransferHandler;
        }

        [Authorize(Policy = StockFlowPolicies.InventoryRead)]
        [HttpGet]
        [ProducesResponseType(
            typeof(GetInventoryResult),
            StatusCodes.Status200OK)]
        [ProducesResponseType(
            typeof(ValidationProblemDetails),
            StatusCodes.Status400BadRequest)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<GetInventoryResult>> Get(
            [FromQuery] GetInventoryRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _queryHandler.HandleAsync(
                new GetInventoryQuery(
                    request.PageNumber,
                    request.PageSize,
                    request.ProductId,
                    request.WarehouseId),
                cancellationToken);

            return Ok(result);
        }

        [Authorize(Policy = StockFlowPolicies.InventoryRead)]
        [HttpGet("movements")]
        [ProducesResponseType(
            typeof(GetInventoryMovementsResult),
            StatusCodes.Status200OK)]
        [ProducesResponseType(
            typeof(ValidationProblemDetails),
            StatusCodes.Status400BadRequest)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status403Forbidden)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<GetInventoryMovementsResult>> GetMovements(
            [FromQuery] GetInventoryMovementsRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _movementQueryHandler.HandleAsync(
                new GetInventoryMovementsQuery(
                    request.PageNumber,
                    request.PageSize,
                    request.ProductId,
                    request.WarehouseId,
                    request.Type,
                    request.From,
                    request.To),
                cancellationToken);

            return Ok(result);
        }

        [Authorize(Policy = StockFlowPolicies.InventoryRead)]
        [HttpGet("reconciliation")]
        [ProducesResponseType(
            typeof(GetInventoryReconciliationResult),
            StatusCodes.Status200OK)]
        [ProducesResponseType(
            typeof(ValidationProblemDetails),
            StatusCodes.Status400BadRequest)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status403Forbidden)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<GetInventoryReconciliationResult>> GetReconciliation(
            [FromQuery] GetInventoryRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _reconciliationHandler.HandleAsync(
                new GetInventoryReconciliationQuery(
                    request.PageNumber,
                    request.PageSize,
                    request.ProductId,
                    request.WarehouseId),
                cancellationToken);

            return Ok(result);
        }

        [Authorize(Policy = StockFlowPolicies.TransfersRead)]
        [HttpGet("outstanding-transfers")]
        [ProducesResponseType(
            typeof(GetOutstandingTransfersResult),
            StatusCodes.Status200OK)]
        [ProducesResponseType(
            typeof(ValidationProblemDetails),
            StatusCodes.Status400BadRequest)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status403Forbidden)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<GetOutstandingTransfersResult>> GetOutstandingTransfers(
            [FromQuery] GetInventoryRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _outstandingTransferHandler.HandleAsync(
                new GetOutstandingTransfersQuery(
                    request.PageNumber,
                    request.PageSize,
                    request.ProductId,
                    request.WarehouseId),
                cancellationToken);

            return Ok(result);
        }

        [Authorize(Policy = StockFlowPolicies.InventoryReceive)]
        [HttpPost("receive")]
        [ProducesResponseType(
            typeof(ReceiveStockResult),
            StatusCodes.Status200OK)]
        [ProducesResponseType(
            typeof(ValidationProblemDetails),
            StatusCodes.Status400BadRequest)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status404NotFound)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status409Conflict)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ReceiveStockResult>> Receive(
            [FromBody] ReceiveStockRequest request,
            CancellationToken cancellationToken)
        {
            var command = new ReceiveStockCommand(
                request.ProductId!.Value,
                request.WarehouseId!.Value,
                request.Quantity!.Value);

            var result = await _handler.HandleAsync(
                command,
                cancellationToken);

            return Ok(result);
        }
    }
}
