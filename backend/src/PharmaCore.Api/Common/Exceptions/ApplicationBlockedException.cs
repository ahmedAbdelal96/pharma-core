namespace PharmaCore.Api.Common.Exceptions;

public sealed class ApplicationBlockedException(
    string message,
    IReadOnlyList<string> decisionCodes) : Exception(message)
{
    public IReadOnlyList<string> DecisionCodes { get; } = decisionCodes;
}
