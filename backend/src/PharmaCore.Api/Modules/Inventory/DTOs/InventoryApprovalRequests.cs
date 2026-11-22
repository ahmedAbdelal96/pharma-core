using System.ComponentModel.DataAnnotations;

namespace PharmaCore.Api.Modules.Inventory.DTOs;

public sealed class ApproveInventoryWorkflowRequest
{
    [Range(1, uint.MaxValue)]
    public uint ConcurrencyToken { get; set; }

    [Required, StringLength(500)]
    public string Reason { get; set; } = string.Empty;
}
