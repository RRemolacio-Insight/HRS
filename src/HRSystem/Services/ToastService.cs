namespace HRSystem.Services;

public enum ToastKind { Success, Error }

public sealed record Toast(Guid Id, string Message, ToastKind Kind);

/// <summary>Per-circuit notification queue rendered by the ToastHost in the layout.</summary>
public class ToastService
{
    private readonly Lock _gate = new();
    private readonly List<Toast> _toasts = [];

    public IReadOnlyList<Toast> Snapshot()
    {
        lock (_gate) return _toasts.ToList();
    }

    public event Action? Changed;

    public void Success(string message) => Show(message, ToastKind.Success);

    public void Error(string message) => Show(message, ToastKind.Error);

    public void Report(OperationResult result, string successMessage)
    {
        if (result.Succeeded) Success(successMessage);
        else Error(result.Error ?? "Something went wrong.");
    }

    public void Dismiss(Guid id)
    {
        bool removed;
        lock (_gate) removed = _toasts.RemoveAll(t => t.Id == id) > 0;
        if (removed) Changed?.Invoke();
    }

    private void Show(string message, ToastKind kind)
    {
        var toast = new Toast(Guid.NewGuid(), message, kind);
        lock (_gate)
        {
            _toasts.Add(toast);
            if (_toasts.Count > 3) _toasts.RemoveAt(0);
        }
        Changed?.Invoke();

        _ = Task.Delay(kind == ToastKind.Error ? 6000 : 3500).ContinueWith(_ => Dismiss(toast.Id));
    }
}
