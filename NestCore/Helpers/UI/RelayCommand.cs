// FILE: NestCore/Helpers/UI/RelayCommand.cs
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Threading;
using System.Diagnostics;
using System.Windows.Input;

namespace Mikew.NestCore.Helpers.UI;

/// <summary>Shared command base with optional change notifications for nested-property binding.</summary>
public abstract class CommandBase : ICommand, INotifyPropertyChanged
{
    public event EventHandler? CanExecuteChanged;
    public event PropertyChangedEventHandler? PropertyChanged;

    public abstract bool CanExecute(object? parameter);
    public abstract void Execute(object? parameter);

    protected void RaiseCanExecuteChanged()
        => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

/// <summary>Simple synchronous command.</summary>
public sealed class RelayCommand : CommandBase
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public override bool CanExecute(object? parameter)
        => _canExecute?.Invoke() ?? true;

    public override void Execute(object? parameter)
    {
        if (CanExecute(parameter)) _execute();
    }

    public void NotifyCanExecuteChanged()
        => RaiseCanExecuteChanged();
}

/// <summary>Simple synchronous command with a parameter.</summary>
public sealed class RelayCommand<T> : CommandBase
{
    private readonly Action<T?> _execute;
    private readonly Func<T?, bool>? _canExecute;

    public RelayCommand(Action<T?> execute, Func<T?, bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public override bool CanExecute(object? parameter)
        => _canExecute?.Invoke((T?)parameter) ?? true;

    public override void Execute(object? parameter)
    {
        if (CanExecute(parameter)) _execute((T?)parameter);
    }

    public void NotifyCanExecuteChanged()
        => RaiseCanExecuteChanged();
}

/// <summary>Worker returns plain data; only the owning game-thread session can apply it.
/// Do not access game APIs or mutate binding state in the worker.</summary>
public sealed class AsyncRelayCommand<TParameter, TResult> : CommandBase
{
    private readonly UiDispatchSession _session;
    private readonly Func<TParameter?, CancellationToken, Task<TResult>> _work;
    private readonly Action<TResult> _apply;
    private readonly Func<TParameter?, bool>? _canExecute;
    private readonly Action<Exception>? _onError;
    private bool _isExecuting;
    public bool IsExecuting => _isExecuting;
    public Exception? LastError { get; private set; }
    public bool WasCancelled { get; private set; }

    public AsyncRelayCommand(UiDispatchSession session,
        Func<TParameter?, CancellationToken, Task<TResult>> work, Action<TResult> apply,
        Func<TParameter?, bool>? canExecute = null, Action<Exception>? onError = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _work = work ?? throw new ArgumentNullException(nameof(work));
        _apply = apply ?? throw new ArgumentNullException(nameof(apply));
        _canExecute = canExecute;
        _onError = onError;
    }

    public override bool CanExecute(object? parameter)
        => _session.IsOwner && !IsExecuting && (parameter is TParameter || parameter is null) &&
            (_canExecute?.Invoke(parameter is null ? default : (TParameter)parameter) ?? true);

    public override void Execute(object? parameter)
    {
        if (!CanExecute(parameter)) return;
        LastError = null;
        WasCancelled = false;
        _isExecuting = true;
        NotifyState();
        if (!_session.IsOwner) return;
        var value = parameter is null ? default : (TParameter)parameter;
        _ = RunAsync(value);
    }

    private async Task RunAsync(TParameter? parameter)
    {
        try
        {
            var result = await Task.Run(() => _work(parameter, _session.Token), _session.Token).ConfigureAwait(false);
            _session.TryPost(() => Complete(result, null, false));
        }
        catch (OperationCanceledException)
        {
            _session.TryPost(() => Complete(default, null, true));
        }
        catch (Exception error)
        {
            _session.TryPost(() => Complete(default, error, false));
        }
    }

    private void Complete(TResult? value, Exception? error, bool cancelled)
    {
        if (!_session.IsOwner) return;
        try
        {
            if (!cancelled && error is null) _apply(value!);
        }
        catch (Exception ex) { error = ex; }
        finally
        {
            if (_session.IsOwner)
            {
                LastError = error;
                WasCancelled = cancelled;
                _isExecuting = false;
                NotifyState();
                if (error is not null && _session.IsOwner)
                {
                    Trace.TraceError("UI command: {0}", error);
                    _onError?.Invoke(error);
                }
            }
        }
    }
    private void NotifyState()
    {
        if (_session.IsOwner) OnPropertyChanged(nameof(LastError));
        if (_session.IsOwner) OnPropertyChanged(nameof(WasCancelled));
        if (_session.IsOwner) OnPropertyChanged(nameof(IsExecuting));
        if (_session.IsOwner) RaiseCanExecuteChanged();
    }
}
