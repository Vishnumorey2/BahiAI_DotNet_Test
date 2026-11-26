using BahiAI.Api.Services;
namespace BahiAI.Api.Models;


public record TallyTransferPreviewRequest(
    string Company,
    string DocumentId
);

public record TallyTransferPreviewResponse(
    string Company,
    string DocumentId,
    string InvoiceNumber,
    string Status,
    IndianInvoice Invoice,
    LedgerMappingResult MappingResult,
    bool ReadyForTransfer
);