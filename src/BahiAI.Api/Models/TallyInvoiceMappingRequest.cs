using BahiAI.Api.Models;

namespace BahiAI.Api.Models;

public record TallyInvoiceMappingRequest(
    string Company,
    IndianInvoice Invoice
);