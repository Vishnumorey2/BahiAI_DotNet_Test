using BahiAI.Api.Models;

namespace BahiAI.Api.Services;

public class TallyLedgerMappingService
{
    public LedgerMappingResult MapInvoice(
        IndianInvoice invoice,
        List<TallyMaster> masters)
    {
        var ledgers = masters
            .Where(x => x.Type.Equals(
                "LEDGER",
                StringComparison.OrdinalIgnoreCase))
            .ToList();

        var supplier = FindSupplierLedger(
            invoice.SupplierName,
            ledgers);

        var purchase = FindPurchaseLedger(ledgers);

        var cgst = FindTaxLedger(
            ledgers,
            "CGST",
            invoice.CGST,
            invoice.TaxableAmount);

        var sgst = FindTaxLedger(
            ledgers,
            "SGST",
            invoice.SGST,
            invoice.TaxableAmount);

        var igst = FindTaxLedger(
            ledgers,
            "IGST",
            invoice.IGST,
            invoice.TaxableAmount);

        var mappings = new List<LedgerMapping>
        {
            CreateMapping(
                "Supplier",
                invoice.SupplierName,
                supplier,
                true),

            CreateMapping(
                "Purchase",
                "Purchase ledger",
                purchase,
                true),

            CreateTaxMapping(
                "CGST",
                "CGST Input",
                invoice.CGST,
                cgst),

            CreateTaxMapping(
                "SGST",
                "SGST Input",
                invoice.SGST,
                sgst),

            CreateTaxMapping(
                "IGST",
                "IGST Input",
                invoice.IGST,
                igst)
        };

        var unmapped = mappings
            .Where(x => x.IsRequired && !x.IsMapped)
            .Select(x => x.MappingType)
            .ToList();

        return new LedgerMappingResult(
            IsComplete: unmapped.Count == 0,
            Mappings: mappings,
            UnmappedItems: unmapped
        );
    }

    // ---------------- SUPPLIER MATCHING ----------------

    private static TallyMaster? FindSupplierLedger(
        string? supplierName,
        List<TallyMaster> ledgers)
    {
        if (string.IsNullOrWhiteSpace(supplierName))
            return null;

        var normalizedSupplier = Normalize(supplierName);

        var candidates = ledgers
            .Where(x =>
            {
                var normalizedLedger = Normalize(x.Name);

                return normalizedLedger == normalizedSupplier ||
                       normalizedLedger.Contains(normalizedSupplier) ||
                       normalizedSupplier.Contains(normalizedLedger);
            })
            .OrderByDescending(x =>
                Normalize(x.Name) == normalizedSupplier)
            .ToList();

        return candidates.FirstOrDefault();
    }

    // ---------------- PURCHASE LEDGER ----------------

    private static TallyMaster? FindPurchaseLedger(
        List<TallyMaster> ledgers)
    {
        var purchaseKeywords = new[]
        {
            "purchase",
            "purchases",
            "purchase goods",
            "purchase account"
        };

        return ledgers
            .Where(x =>
                purchaseKeywords.Any(keyword =>
                    Normalize(x.Name).Contains(Normalize(keyword))))
            .OrderByDescending(x =>
                Normalize(x.Name).Contains("purchasegoods"))
            .ThenByDescending(x =>
                Normalize(x.Name) == "purchase")
            .FirstOrDefault();
    }

    // ---------------- TAX LEDGER ----------------

    private static TallyMaster? FindTaxLedger(
        List<TallyMaster> ledgers,
        string taxType,
        decimal taxAmount,
        decimal taxableAmount)
    {
        // Zero tax means that this tax component is not applicable.
        if (taxAmount <= 0 || taxableAmount <= 0)
            return null;

        var taxRate = Math.Round(
            taxAmount / taxableAmount * 100,
            2);

        var candidates = ledgers
            .Where(x =>
                Normalize(x.Name).Contains(Normalize(taxType)))
            .ToList();

        if (candidates.Count == 0)
            return null;

        // Prefer the ledger with the matching tax rate.
        return candidates.FirstOrDefault(x =>
                   ExtractTaxRate(x.Name) == taxRate)
               ?? candidates.FirstOrDefault();
    }

    private static decimal? ExtractTaxRate(string ledgerName)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            ledgerName,
            @"(\d+(?:\.\d+)?)\s*%");

        if (!match.Success)
            return null;

        if (decimal.TryParse(
            match.Groups[1].Value,
            out var rate))
        {
            return rate;
        }

        return null;
    }

    // ---------------- MAPPING CREATION ----------------

    private static LedgerMapping CreateMapping(
        string mappingType,
        string? sourceValue,
        TallyMaster? matchedLedger,
        bool isRequired)
    {
        return new LedgerMapping(
            MappingType: mappingType,
            SourceValue: sourceValue,
            MatchedLedger: matchedLedger,
            IsMapped: matchedLedger != null,
            IsRequired: isRequired,
            Status: matchedLedger != null
                ? "Mapped"
                : "Unmapped"
        );
    }

    private static LedgerMapping CreateTaxMapping(
        string mappingType,
        string sourceValue,
        decimal taxAmount,
        TallyMaster? matchedLedger)
    {
        // Tax component is not applicable when amount is zero.
        if (taxAmount <= 0)
        {
            return new LedgerMapping(
                MappingType: mappingType,
                SourceValue: sourceValue,
                MatchedLedger: null,
                IsMapped: true,
                IsRequired: false,
                Status: "NotApplicable"
            );
        }

        return CreateMapping(
            mappingType,
            sourceValue,
            matchedLedger,
            true);
    }

    // ---------------- NORMALIZATION ----------------

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        return new string(
            value.ToLowerInvariant()
                .Where(char.IsLetterOrDigit)
                .ToArray());
    }
}

// ---------------- RESPONSE MODELS ----------------

public record LedgerMapping(
    string MappingType,
    string? SourceValue,
    TallyMaster? MatchedLedger,
    bool IsMapped,
    bool IsRequired,
    string Status
);

public record LedgerMappingResult(
    bool IsComplete,
    List<LedgerMapping> Mappings,
    List<string> UnmappedItems
);