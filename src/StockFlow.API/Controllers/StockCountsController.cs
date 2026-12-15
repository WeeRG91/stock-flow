using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using StockFlow.API.Contracts.StockCounts;
using StockFlow.Application.Authorization;
using StockFlow.Application.StockCounts;
using StockFlow.Application.StockCounts.AddStockCountLine;
using StockFlow.Application.StockCounts.ApplyStockCount;
using StockFlow.Application.StockCounts.ApproveStockCount;
using StockFlow.Application.StockCounts.CreateStockCount;
using StockFlow.Application.StockCounts.GetStockCountById;
using StockFlow.Application.StockCounts.GetStockCountInventorySnapshot;
using StockFlow.Application.StockCounts.GetStockCounts;
using StockFlow.Application.StockCounts.RejectStockCount;
using StockFlow.Application.StockCounts.RemoveStockCountLine;
using StockFlow.Application.StockCounts.SubmitStockCount;
using StockFlow.Domain.Enums;

namespace StockFlow.API.Controllers
{
    [Route("api/stock-counts")]
    [ApiController]
    public sealed class StockCountsController : ControllerBase
    {
        private readonly GetStockCountsQueryHandler _listHandler;
        private readonly GetStockCountByIdQueryHandler _detailsHandler;
        private readonly GetStockCountInventorySnapshotQueryHandler _snapshotHandler;
        private readonly CreateStockCountCommandHandler _createHandler;
        private readonly AddStockCountLineCommandHandler _addLineHandler;
        private readonly RemoveStockCountLineCommandHandler _removeLineHandler;
        private readonly SubmitStockCountCommandHandler _submitHandler;
        private readonly ApproveStockCountCommandHandler _approveHandler;
        private readonly RejectStockCountCommandHandler _rejectHandler;
        private readonly ApplyStockCountCommandHandler _applyHandler;

        public StockCountsController(
            GetStockCountsQueryHandler listHandler,
            GetStockCountByIdQueryHandler detailsHandler,
            CreateStockCountCommandHandler createHandler,
            GetStockCountInventorySnapshotQueryHandler snapshotHandler,
            AddStockCountLineCommandHandler addLineHandler,
            RemoveStockCountLineCommandHandler removeLineHandler,
            SubmitStockCountCommandHandler submitHandler,
            ApproveStockCountCommandHandler approveHandler,
            RejectStockCountCommandHandler rejectHandler,
            ApplyStockCountCommandHandler applyHandler)
        {
            ArgumentNullException.ThrowIfNull(listHandler);
            ArgumentNullException.ThrowIfNull(detailsHandler);
            ArgumentNullException.ThrowIfNull(snapshotHandler);
            ArgumentNullException.ThrowIfNull(createHandler);
            ArgumentNullException.ThrowIfNull(addLineHandler);
            ArgumentNullException.ThrowIfNull(removeLineHandler);
            ArgumentNullException.ThrowIfNull(submitHandler);
            ArgumentNullException.ThrowIfNull(approveHandler);
            ArgumentNullException.ThrowIfNull(rejectHandler);
            ArgumentNullException.ThrowIfNull(applyHandler);

            _listHandler = listHandler;
            _detailsHandler = detailsHandler;
            _snapshotHandler = snapshotHandler;
            _createHandler = createHandler;
            _addLineHandler = addLineHandler;
            _removeLineHandler = removeLineHandler;
            _submitHandler = submitHandler;
            _approveHandler = approveHandler;
            _rejectHandler = rejectHandler;
            _applyHandler = applyHandler;
        }

        [HttpGet]
        [Authorize(Policy = StockFlowPolicies.StockCountsRead)]
        [ProducesResponseType(
            typeof(GetStockCountsResult),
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
        public async Task<ActionResult<GetStockCountsResult>> GetPage(
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] StockCountStatus? status = null,
            [FromQuery] string? search = null,
            [FromQuery] Guid? warehouseId = null,
            CancellationToken cancellationToken = default)
        {
            var result = await _listHandler.HandleAsync(
                new GetStockCountsQuery(
                    pageNumber,
                    pageSize,
                    status,
                    search,
                    warehouseId),
                cancellationToken);

            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [Authorize(Policy = StockFlowPolicies.StockCountsRead)]
        [ProducesResponseType(
            typeof(StockCountDetailsDto),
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
            StatusCodes.Status404NotFound)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<StockCountDetailsDto>> GetById(
            [FromRoute] Guid id,
            CancellationToken cancellationToken)
        {
            var result = await _detailsHandler.HandleAsync(
                new GetStockCountByIdQuery(id),
                cancellationToken);

            return Ok(result);
        }

        [HttpGet("{id:guid}/inventory/{inventoryId:guid}/snapshot")]
        [Authorize(Policy = StockFlowPolicies.StockCountsManage)]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [ProducesResponseType(
            typeof(GetStockCountInventorySnapshotResult),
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
            StatusCodes.Status404NotFound)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status409Conflict)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<GetStockCountInventorySnapshotResult>> GetInventorySnapshot(
            [FromRoute] Guid id,
            [FromRoute] Guid inventoryId,
            CancellationToken cancellationToken)
        {
            var result = await _snapshotHandler.HandleAsync(
                new GetStockCountInventorySnapshotQuery(id, inventoryId),
                cancellationToken);

            return Ok(result);
        }

        [HttpPost]
        [Authorize(Policy = StockFlowPolicies.StockCountsManage)]
        [ProducesResponseType(
            typeof(CreateStockCountResult),
            StatusCodes.Status201Created)]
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
            StatusCodes.Status404NotFound)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status409Conflict)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<CreateStockCountResult>> Create(
            [FromBody] CreateStockCountRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _createHandler.HandleAsync(
                new CreateStockCountCommand(
                    request.WarehouseId!.Value,
                    request.Reference!),
                cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new { id = result.StockCountId },
                result);
        }

        [HttpPost("{id:guid}/lines")]
        [Authorize(Policy = StockFlowPolicies.StockCountsManage)]
        [ProducesResponseType(
            typeof(AddStockCountLineResult),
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
            StatusCodes.Status404NotFound)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status409Conflict)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<AddStockCountLineResult>> AddLine(
            [FromRoute] Guid id,
            [FromBody] AddStockCountLineRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _addLineHandler.HandleAsync(
                new AddStockCountLineCommand(
                    id,
                    request.ExpectedVersion!.Value,
                    request.InventoryId!.Value,
                    request.ExpectedInventoryVersion!,
                    request.CountedQuantity!.Value,
                    request.Notes!),
                cancellationToken);

            return Ok(result);
        }

        [HttpPost("{id:guid}/lines/{lineId:guid}/remove")]
        [Authorize(Policy = StockFlowPolicies.StockCountsManage)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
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
            StatusCodes.Status404NotFound)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status409Conflict)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> RemoveLine(
            [FromRoute] Guid id,
            [FromRoute] Guid lineId,
            [FromBody] StockCountVersionRequest request,
            CancellationToken cancellationToken)
        {
            await _removeLineHandler.HandleAsync(
                new RemoveStockCountLineCommand(
                    id,
                    request.ExpectedVersion!.Value,
                    lineId),
                cancellationToken);

            return NoContent();
        }

        [HttpPost("{id:guid}/submit")]
        [Authorize(Policy = StockFlowPolicies.StockCountsSubmit)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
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
            StatusCodes.Status404NotFound)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status409Conflict)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Submit(
            [FromRoute] Guid id,
            [FromBody] StockCountVersionRequest request,
            CancellationToken cancellationToken)
        {
            await _submitHandler.HandleAsync(
                new SubmitStockCountCommand(
                    id,
                    request.ExpectedVersion!.Value),
                cancellationToken);

            return NoContent();
        }

        [HttpPost("{id:guid}/approve")]
        [Authorize(Policy = StockFlowPolicies.StockCountsReview)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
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
            StatusCodes.Status404NotFound)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status409Conflict)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Approve(
            [FromRoute] Guid id,
            [FromBody] ReviewStockCountRequest request,
            CancellationToken cancellationToken)
        {
            await _approveHandler.HandleAsync(
                new ApproveStockCountCommand(
                    id,
                    request.ExpectedVersion!.Value,
                    request.Reason!),
                cancellationToken);

            return NoContent();
        }

        [HttpPost("{id:guid}/reject")]
        [Authorize(Policy = StockFlowPolicies.StockCountsReview)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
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
            StatusCodes.Status404NotFound)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status409Conflict)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Reject(
            [FromRoute] Guid id,
            [FromBody] ReviewStockCountRequest request,
            CancellationToken cancellationToken)
        {
            await _rejectHandler.HandleAsync(
                new RejectStockCountCommand(
                    id,
                    request.ExpectedVersion!.Value,
                    request.Reason!),
                cancellationToken);

            return NoContent();
        }

        [HttpPost("{id:guid}/apply")]
        [Authorize(Policy = StockFlowPolicies.StockCountsApply)]
        [ProducesResponseType(
            typeof(ApplyStockCountResult),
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
            StatusCodes.Status404NotFound)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status409Conflict)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ApplyStockCountResult>> Apply(
            [FromRoute] Guid id,
            [FromBody] StockCountVersionRequest request,
            CancellationToken cancellationToken)
        {
            var result = await _applyHandler.HandleAsync(
                new ApplyStockCountCommand(
                    id,
                    request.ExpectedVersion!.Value),
                cancellationToken);

            return Ok(result);
        }
    }
}
