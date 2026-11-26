using Microsoft.AspNetCore.Mvc;
using BahiAI.Api.Services;
using BahiAI.Api.Models;

namespace BahiAI.Api.Controllers;

[ApiController]
[Route("api/documents")]
public class DocumentsController(
    DocumentStore store,
    PaddleOcrService ocrService,
    InvoiceParserService invoiceParser,
    InvoiceValidationService invoiceValidationService) : ControllerBase
{
    // GET: api/documents
    // List all documents
    [HttpGet]
    public IActionResult List() => Ok(store.All());


    // GET: api/documents/{id}
    // Get a single document
    [HttpGet("{id}")]
    public IActionResult GetById(string id)
    {
        var document = store.Get(id);

        if (document is null)
        {
            return NotFound(new
            {
                message = "Document not found."
            });
        }

        return Ok(document);
    }


    // PUT: api/documents/{id}/review
    // Update invoice data after human review and revalidate
    [HttpPut("{id}/review")]
    public IActionResult Review(
        string id,
        [FromBody] DocumentReviewRequest request)
    {
        var document = store.Get(id);

        if (document is null)
        {
            return NotFound(new
            {
                message = "Document not found."
            });
        }

        // Only Uploaded documents can be reviewed.
        if (document.Status != "Uploaded")
        {
            return Conflict(new
            {
                message = $"Document cannot be reviewed because its current status is '{document.Status}'."
            });
        }

        // Revalidate the corrected invoice data.
        var validation = invoiceValidationService.Validate(request.Invoice);

        // Save corrected invoice and updated validation.
        var result = store.Review(
            id,
            request.Invoice,
            validation
        );

        if (result is null)
        {
            return Conflict(new
            {
                message = "Document review failed. It may have been processed concurrently."
            });
        }

        return Ok(new
        {
            message = "Document reviewed and updated successfully.",
            document = result,
            validation
        });
    }


    // POST: api/documents/upload
    // Upload, OCR, parse, validate and store a document
    [HttpPost("upload")]
    public async Task<IActionResult> Upload(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new
            {
                error = "Please select a file"
            });
        }

        // Save uploaded file
        var uploadDirectory = Path.Combine(
            Directory.GetCurrentDirectory(),
            "TestData",
            "Uploads"
        );

        Directory.CreateDirectory(uploadDirectory);

        var filePath = Path.Combine(
            uploadDirectory,
            $"{Guid.NewGuid()}_{Path.GetFileName(file.FileName)}"
        );

        await using (var stream = new FileStream(filePath, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        // OCR output directory
        var outputDirectory = Path.Combine(
            Directory.GetCurrentDirectory(),
            "TestData",
            "OCRResults",
            Path.GetFileNameWithoutExtension(file.FileName) + "_" + Guid.NewGuid()
        );

        try
        {
            // 1. Extract OCR data
            var extractedJson = await ocrService.ProcessAsync(
                filePath,
                outputDirectory
            );

            // 2. Parse OCR into structured invoice
            var parsedInvoice = invoiceParser.Parse(extractedJson);

            // 3. Validate extracted invoice
            var validationResults = invoiceValidationService.Validate(
                parsedInvoice
            );

            // 4. Store document
            var record = store.Add(
                file.FileName,
                extractedJson,
                parsedInvoice,
                validationResults
            );

            // 5. Return complete response
            return Ok(new
            {
                document = record,
                receivedBytes = file.Length,
                ocrCompleted = true,
                extractedData = extractedJson,
                parsedInvoice = parsedInvoice,
                validation = new
                {
                    completed = true,
                    isValid = validationResults.IsValid,
                    errors = validationResults.Errors,
                    warnings = validationResults.Warnings
                }
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                error = "Document processing failed",
                details = ex.Message
            });
        }
    }


    // POST: api/documents/{id}/approve
    // Approve a document
    [HttpPost("{id}/approve")]
    public IActionResult Approve(
        string id,
        [FromBody] ApprovalRequest request)
    {
        var document = store.Get(id);

        if (document is null)
        {
            return NotFound(new
            {
                message = "Document not found."
            });
        }

        // Prevent approval when validation errors exist.
        if (document.Validation is not null && !document.Validation.IsValid)
        {
            return Conflict(new
            {
                message = "Document cannot be approved because validation errors exist.",
                errors = document.Validation.Errors
            });
        }

        // Only Uploaded documents can be approved.
        if (document.Status != "Uploaded")
        {
            return Conflict(new
            {
                message = $"Document cannot be approved because its current status is '{document.Status}'."
            });
        }

        var result = store.Approve(id, request.Note);

        if (result is null)
        {
            return Conflict(new
            {
                message = "Document approval failed. It may have already been processed."
            });
        }

        return Ok(result);
    }


    // POST: api/documents/{id}/reject
    // Reject a document
    [HttpPost("{id}/reject")]
    public IActionResult Reject(
        string id,
        [FromBody] ApprovalRequest request)
    {
        var document = store.Get(id);

        // Document doesn't exist
        if (document is null)
        {
            return NotFound(new
            {
                message = "Document not found."
            });
        }

        // Only Uploaded documents can be rejected.
        if (document.Status != "Uploaded")
        {
            return Conflict(new
            {
                message = $"Document cannot be rejected because its current status is '{document.Status}'."
            });
        }

        var result = store.Reject(id, request.Note);

        if (result is null)
        {
            return Conflict(new
            {
                message = "Document rejection failed. It may have already been processed."
            });
        }

        return Ok(result);
    }


    // POST: api/documents/mock/{scenario}
    // Create mock documents for testing (Development only)
    [HttpPost("mock/{scenario}")]
    public IActionResult CreateMockDocument(
        string scenario,
        [FromServices] IWebHostEnvironment environment)
    {
        // Mock endpoint is available only in Development
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        var invoice = scenario.ToLower() switch
        {
            // Valid invoice — should be approvable
            "valid" => new IndianInvoice(
                SupplierName: "ABC Traders",
                SupplierGSTIN: "29ABCDE1234F1Z5",
                SupplierPAN: "ABCDE1234F",
                InvoiceNumber: "INV-VALID-001",
                InvoiceDate: DateTime.Today,
                BuyerName: "XYZ Enterprises",
                BuyerGSTIN: "29ABCDE1234F1Z5",
                PlaceOfSupply: "Karnataka",
                TaxableAmount: 1000,
                CGST: 90,
                SGST: 90,
                IGST: 0,
                TotalAmount: 1180,
                Items: new List<InvoiceItem>
                {
                    new(
                        "Test Product",
                        "1001",
                        1,
                        "PCS",
                        1000,
                        1000,
                        90,
                        90,
                        0,
                        1180
                    )
                }
            ),

            // Invalid invoice — approval should be blocked
            "invalid" => new IndianInvoice(
                SupplierName: null,
                SupplierGSTIN: "INVALID-GSTIN",
                SupplierPAN: null,
                InvoiceNumber: null,
                InvoiceDate: null,
                BuyerName: "XYZ Enterprises",
                BuyerGSTIN: "INVALID-GSTIN",
                PlaceOfSupply: "Karnataka",
                TaxableAmount: 1000,
                CGST: 90,
                SGST: 90,
                IGST: 0,
                TotalAmount: 1300,
                Items: new List<InvoiceItem>()
            ),

            // Valid invoice with warnings — should still be approvable
            "warning" => new IndianInvoice(
                SupplierName: "ABC Traders",
                SupplierGSTIN: "INVALID-GSTIN",
                SupplierPAN: "ABCDE1234F",
                InvoiceNumber: "INV-WARNING-001",
                InvoiceDate: DateTime.Today,
                BuyerName: "XYZ Enterprises",
                BuyerGSTIN: "INVALID-GSTIN",
                PlaceOfSupply: "Karnataka",
                TaxableAmount: 1000,
                CGST: 90,
                SGST: 90,
                IGST: 0,
                TotalAmount: 1180,
                Items: new List<InvoiceItem>
                {
                    new(
                        "Test Product",
                        "1001",
                        1,
                        "PCS",
                        1000,
                        1000,
                        90,
                        90,
                        0,
                        1180
                    )
                }
            ),

            _ => null
        };

        if (invoice is null)
        {
            return BadRequest(new
            {
                message = "Unknown scenario. Use: valid, invalid, or warning."
            });
        }

        var validation = invoiceValidationService.Validate(invoice);

        var record = store.Add(
            $"MOCK_{scenario.ToUpper()}_INVOICE.json",
            extractedJson: null,
            parsedInvoice: invoice,
            validation: validation
        );

        return Ok(new
        {
            message = "Mock document created without OCR.",
            scenario,
            document = record,
            validation
        });
    }
}