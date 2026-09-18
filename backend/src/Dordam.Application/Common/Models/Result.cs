namespace Dordam.Application.Common.Models;

/// <summary>Why an operation failed, so the API can pick a status code without parsing strings.</summary>
public enum ResultError
{
    None = 0,
    Validation = 1,
    Unauthorized = 2,
    NotFound = 3,
    Conflict = 4,

    /// <summary>A dependency we do not control is down or misconfigured. Retrying may work.</summary>
    Unavailable = 5,

    /// <summary>The caller is inside a cooldown of its own making, e.g. a resend sent too soon.</summary>
    TooManyRequests = 6,

    /// <summary>The action is real and well-formed, but the business's plan does not include it.</summary>
    PlanRequired = 7,
}

/// <summary>
/// Outcome of a use case. Expected failures — a duplicate email, a bad password — travel as
/// values rather than exceptions, so only genuinely exceptional things throw.
/// </summary>
public class Result<T>
{
    private Result(bool isSuccess, T? value, ResultError error, string? message)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
        Message = message;
    }

    public bool IsSuccess { get; }

    public T? Value { get; }

    public ResultError Error { get; }

    public string? Message { get; }

    public static Result<T> Success(T value) => new(true, value, ResultError.None, null);

    public static Result<T> Failure(ResultError error, string message) =>
        new(false, default, error, message);
}
