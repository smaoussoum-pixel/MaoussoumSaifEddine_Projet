namespace MaoussoumSaifEddine_MVC.Models;

/// <summary>Résultat standard d'une opération métier (succès / échec + message affichable).</summary>
public class OperationResult
{
    public bool Succeeded { get; protected init; }
    public string Message { get; protected init; } = string.Empty;

    public static OperationResult Success(string message = "") => new() { Succeeded = true, Message = message };
    public static OperationResult Failure(string message) => new() { Succeeded = false, Message = message };
}

/// <summary>Résultat d'une opération métier transportant une donnée.</summary>
public class OperationResult<T> : OperationResult
{
    public T? Data { get; private init; }

    public static OperationResult<T> Success(T data, string message = "") =>
        new() { Succeeded = true, Message = message, Data = data };

    public new static OperationResult<T> Failure(string message) =>
        new() { Succeeded = false, Message = message };
}
