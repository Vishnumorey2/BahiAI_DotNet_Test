using Microsoft.AspNetCore.Mvc;
using BahiAI.Api.Services;
using BahiAI.Api.Models;

namespace BahiAI.Api.Controllers;

[ApiController]
[Route("api/tally")]
public class TallyController(
    TallyService tally,
    TallyLedgerMappingService ledgerMappingService,
    DocumentStore documentStore) : ControllerBase
{
    // GET: api/tally/health
    [HttpGet("health")]
    public async Task<IActionResult> Health(CancellationToken ct)
    {
        return Ok(await tally.HealthAsync(ct));
    }

    // GET: api/tally/companies
    [HttpGet("companies")]
    public async Task<IActionResult> Companies(CancellationToken ct)
    {
        try
        {
            return Ok(await tally.CompaniesAsync(ct));
        }
        catch (Exception ex)
        {
            return StatusCode(502, new
            {
                error = "Tally company discovery failed",
                detail = ex.Message
            });
        }
    }

    // GET: api/tally/masters
    [HttpGet("masters")]
    public async Task<IActionResult> Masters(
        [FromQuery] string company,
        [FromQuery] string collection = "Ledger",
        CancellationToken ct = default)
    {
        try
        {
            return Ok(await tally.MastersAsync(company, collection, ct));
        }
        catch (Exception ex)
        {
            return StatusCode(502, new
            {
                error = "Tally master fetch failed",
                detail = ex.Message
            });
        }
    }

    // POST: api/tally/map-invoice
    // Fetch Tally ledger masters and map them to invoice fields.
    [HttpPost("map-invoice")]
    public async Task<IActionResult> MapInvoice(
        [FromBody] TallyInvoiceMappingRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Company))
        {
            return BadRequest(new
            {
                message = "Tally company name is required."
            });
        }

        if (request.Invoice is null)
        {
            return BadRequest(new
            {
                message = "Invoice data is required."
            });
        }

        try
        {
            // 1. Fetch actual ledger masters from Tally.
            var masters = await tally.MastersAsync(
                request.Company,
                "Ledger",
                ct
            );

            // 2. Map invoice data against the fetched ledgers.
            var mappingResult = ledgerMappingService.MapInvoice(
                request.Invoice,
                masters
            );

            // 3. Return mapping suggestions.
            return Ok(new
            {
                company = request.Company,
                invoiceNumber = request.Invoice.InvoiceNumber,
                mappingResult
            });
        }
        catch (Exception ex)
        {
            return StatusCode(502, new
            {
                error = "Invoice ledger mapping failed",
                detail = ex.Message
            });
        }
    }

    // POST: api/tally/transfer-preview
    // Prepare approved invoice data for transfer.
    // This endpoint does NOT send anything to Tally.
    [HttpPost("transfer-preview")]
    public async Task<IActionResult> TransferPreview(
        [FromBody] TallyTransferPreviewRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Company))
        {
            return BadRequest(new
            {
                message = "Tally company name is required."
            });
        }

        if (string.IsNullOrWhiteSpace(request.DocumentId))
        {
            return BadRequest(new
            {
                message = "Document ID is required."
            });
        }

        // 1. Retrieve the document.
        var document = documentStore.Get(request.DocumentId);

        if (document is null)
        {
            return NotFound(new
            {
                message = "Document not found."
            });
        }

        // 2. Only approved documents can be prepared.
        if (!document.Status.Equals(
                "Approved",
                StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new
            {
                message = "Only approved documents can be prepared for transfer.",
                currentStatus = document.Status
            });
        }

        // 3. Ensure invoice data exists.
        if (document.ParsedInvoice is null)
        {
            return BadRequest(new
            {
                message = "Approved document has no parsed invoice data."
            });
        }

        try
        {
            // 4. Fetch actual Tally ledger masters.
            var masters = await tally.MastersAsync(
                request.Company,
                "Ledger",
                ct
            );

            // 5. Map the approved invoice to Tally ledgers.
            var mappingResult = ledgerMappingService.MapInvoice(
                document.ParsedInvoice,
                masters
            );

            // 6. Determine whether the document is ready.
            var readyForTransfer = mappingResult.IsComplete;

            // 7. Return preview only. No data is sent to Tally.
            return Ok(new
            {
                company = request.Company,
                documentId = document.Id,
                fileName = document.FileName,
                invoiceNumber = document.ParsedInvoice.InvoiceNumber,
                documentStatus = document.Status,
                invoice = document.ParsedInvoice,
                mappingResult,
                readyForTransfer,
                message = readyForTransfer
                    ? "Document is ready for Tally transfer."
                    : "Some ledger mappings are incomplete. Resolve them before transfer."
            });
        }
        catch (Exception ex)
        {
            return StatusCode(502, new
            {
                error = "Tally transfer preview failed.",
                detail = ex.Message
            });
        }
    }

    // POST: api/tally/post
    // Existing voucher-posting endpoint.
    [HttpPost("post")]
    public async Task<IActionResult> Post(
        [FromBody] PostVoucherRequest request,
        CancellationToken ct)
    {
        try
        {
            var result = await tally.PostVoucherAsync(
                request.Company,
                request.VoucherXml,
                ct
            );

            return Ok(new
            {
                response = result
            });
        }
        catch (Exception ex)
        {
            return StatusCode(502, new
            {
                error = "Voucher posting failed",
                detail = ex.Message
            });
        }
    }
}