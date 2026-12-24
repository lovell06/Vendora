namespace Vendora.BuildingBlocks.Results;

// Lets shared code read the outcome without knowing the value type.
public interface IResultBase
{
    bool IsFailure { get; }
    Error Error { get; }
}
