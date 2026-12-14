using System;
using System.Threading.Tasks;
using System.Windows.Input;

namespace AtelierPC.ViewModels;

public sealed class AsyncCommand : ICommand
{
	private readonly Func<object?, Task> _execute;

	private readonly Func<object?, bool>? _canExecute;

	private bool _running;

	public event EventHandler? CanExecuteChanged
	{
		add
		{
			CommandManager.RequerySuggested += value;
		}
		remove
		{
			CommandManager.RequerySuggested -= value;
		}
	}

	public AsyncCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null)
	{
		_execute = execute;
		_canExecute = canExecute;
	}

	public AsyncCommand(Func<Task> execute, Func<bool>? canExecute = null)
		: this((object? _) => execute(), (canExecute == null) ? null : ((Func<object, bool>)((object? _) => canExecute())))
	{
	}

	public bool CanExecute(object? parameter)
	{
		if (!_running)
		{
			return _canExecute?.Invoke(parameter) ?? true;
		}
		return false;
	}

	public async void Execute(object? parameter)
	{
		if (!CanExecute(parameter))
		{
			return;
		}
		_running = true;
		CommandManager.InvalidateRequerySuggested();
		try
		{
			await _execute(parameter);
		}
		finally
		{
			_running = false;
			CommandManager.InvalidateRequerySuggested();
		}
	}
}
