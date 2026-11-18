using System.ComponentModel.DataAnnotations;

namespace PharmaCore.Api.Modules.Identity.DTOs;

public sealed record LoginRequest(
    [param: Required, StringLength(100, MinimumLength = 1)] string Username,
    [param: Required, StringLength(200, MinimumLength = 1)] string Password);
