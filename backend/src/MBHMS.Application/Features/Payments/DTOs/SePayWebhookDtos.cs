using System.Text.Json.Serialization;

namespace MBHMS.Application.Features.Payments.DTOs;

public sealed record SePayWebhookPayloadDto
{
    [JsonPropertyName("id")]
    public long Id { get; init; }

    [JsonPropertyName("gateway")]
    public string? Gateway { get; init; }

    [JsonPropertyName("transactionDate")]
    public string? TransactionDate { get; init; }

    [JsonPropertyName("accountNumber")]
    public string? AccountNumber { get; init; }

    [JsonPropertyName("code")]
    public string? Code { get; init; }

    [JsonPropertyName("content")]
    public string? Content { get; init; }

    [JsonPropertyName("transferType")]
    public string? TransferType { get; init; }

    [JsonPropertyName("transferAmount")]
    public decimal TransferAmount { get; init; }

    [JsonPropertyName("accumulated")]
    public decimal? Accumulated { get; init; }

    [JsonPropertyName("subAccount")]
    public string? SubAccount { get; init; }

    [JsonPropertyName("referenceCode")]
    public string? ReferenceCode { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }
}

public sealed record SePayWebhookResultDto
{
    public bool Success { get; init; } = true;
    public bool Matched { get; init; }
    public bool Duplicate { get; init; }
    public bool Ignored { get; init; }
    public string? Reason { get; init; }
    public string? InvoiceCode { get; init; }
    public Guid? TransactionId { get; init; }
}
