namespace PharmaCore.Api.Common.Exceptions;

public sealed class ApplicationForbiddenException(string message = "You are not authorized to perform this action.") : Exception(message);
