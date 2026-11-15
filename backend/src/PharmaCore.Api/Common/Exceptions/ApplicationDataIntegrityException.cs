namespace PharmaCore.Api.Common.Exceptions;

public sealed class ApplicationDataIntegrityException(string message) : Exception(message);
