namespace PharmaCore.Api.Common.Exceptions;

public sealed class ApplicationUnauthorizedException(string message = "Authentication failed.") : Exception(message);
