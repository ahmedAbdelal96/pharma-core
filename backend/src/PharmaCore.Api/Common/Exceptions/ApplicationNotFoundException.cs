namespace PharmaCore.Api.Common.Exceptions;

public sealed class ApplicationNotFoundException(string message) : Exception(message);
