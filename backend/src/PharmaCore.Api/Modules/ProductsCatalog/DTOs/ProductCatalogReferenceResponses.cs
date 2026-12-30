using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.ProductsCatalog.DTOs;

/// <summary>
/// Narrow read contract for modules that need product identity without taking
/// a dependency on ProductsCatalog entities or its management service.
/// </summary>
public sealed record ProductCatalogReferenceResponse(
    Guid Id,
    string NameAr,
    string? NameEn,
    ProductLifecycle Lifecycle,
    UnitEvidenceStatus UnitEvidenceStatus,
    string UnitEvidenceMessage,
    string? PrimaryIdentifier,
    int IdentifierCount,
    bool HasAmbiguousIdentifier,
    bool IsExpiryTracked = true);
