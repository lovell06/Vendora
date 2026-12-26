namespace Vendora.BuildingBlocks.Results;

public enum ErrorType
{
    Unexpected,
    Validation,
    NotFound,
    Conflict,
    Unauthorized,
    Forbidden,

    // Something this service depends on does not answer. Trying again later may work.
    Unavailable
}