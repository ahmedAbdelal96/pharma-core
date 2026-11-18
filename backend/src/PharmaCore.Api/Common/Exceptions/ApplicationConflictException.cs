namespace PharmaCore.Api.Common.Exceptions;

public sealed class ApplicationConflictException(string message) : Exception(message);
