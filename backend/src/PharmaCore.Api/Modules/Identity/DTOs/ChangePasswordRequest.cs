using System.ComponentModel.DataAnnotations;

namespace PharmaCore.Api.Modules.Identity.DTOs;

public sealed record ChangePasswordRequest(
    [param: Required] string CurrentPassword,
    [param: Required, StringLength(200, MinimumLength = 8)] string NewPassword,
    [param: Required] string ConfirmPassword);
