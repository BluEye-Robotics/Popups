using Microsoft.Maui.Platform;

using MPowerKit.Popups.Interfaces;

namespace MPowerKit.Popups;

public partial class PopupService : IPopupService
{
	private static IPopupService? _instance;
	public static IPopupService Current
	{
		get => _instance ??= new PopupService();
		set => _instance = value;
	}

	protected List<PopupPage> InternalPopupStack { get; } = [];
	public IReadOnlyList<PopupPage> PopupStack => InternalPopupStack;

	public virtual ValueTask ShowPopupAsync(PopupPage page, bool animated = true)
	{
		if (PopupStack.Contains(page))
		{
			throw new InvalidOperationException("This popup already presented");
		}

		return ShowPopupAsync(page, GetDefaultParentWindow(), animated);
	}

	/// <summary>
	/// Gets the window a popup shown without one attaches to. With several windows on screen,
	/// that is the one the user is working in; override to tell it the app's way.
	/// </summary>
	/// <returns>The window, or null when the app has none.</returns>
	protected virtual Window? GetDefaultParentWindow()
	{
#if IOS || MACCATALYST
		return FindKeySceneWindow() ?? Application.Current?.Windows[^1];
#else
		return Application.Current?.Windows[^1];
#endif
	}

	public virtual async ValueTask ShowPopupAsync(PopupPage page, Window? attachToWindow, bool animated = true)
	{
		if (PopupStack.Contains(page))
		{
			throw new InvalidOperationException("This popup already presented");
		}
		if (attachToWindow is null)
		{
			throw new InvalidOperationException("Parent window not found");
		}

		animated = animated && AnimationHelper.SystemAnimationsEnabled;

		var pageHandler = page.ToHandler(attachToWindow.Handler.MauiContext!);

		attachToWindow.AddLogicalChild(page);

		page.BackgroundClicked += async (s, e) =>
		{
			if (!page.CloseOnBackgroundClick) return;

			try
			{
				if (e.Handled) return;
				await HidePopupAsync(page, animated);
			}
			catch { }
		};

		if (animated)
		{
			page.PreparingAnimation();
		}

		AttachToWindow(page, pageHandler, attachToWindow!);
		page.SendAppearing();

		InternalPopupStack.Add(page);

		if (animated)
		{
			//HACK: animation needs dispatcher to get page size ready
			await page.Dispatcher.DispatchAsync(page.AppearingAnimation);
		}
	}

	public virtual ValueTask HidePopupAsync(bool animated = true)
	{
		if (PopupStack.Count == 0)
		{
			throw new InvalidOperationException("Popup stack is empty");
		}

		var page = PopupStack[^1];

		return HidePopupAsync(page, animated);
	}

	public virtual ValueTask HidePopupAsync(PopupPage page, bool animated = true)
	{
		return HidePopupAsync(page, page.Window, animated);
	}

	protected virtual async ValueTask HidePopupAsync(PopupPage page, Window parentWindow, bool animated = true)
	{
		if (page.IsClosing) return;

		if (!PopupStack.Contains(page))
		{
			throw new InvalidOperationException("Popup stack does not contain chosen page");
		}
		if (parentWindow is null)
		{
			throw new InvalidOperationException("Parent window not found");
		}

		page.IsClosing = true;

		animated = animated && AnimationHelper.SystemAnimationsEnabled;

		// A popup left half closed covers the window and takes its input for good, so it comes off
		// even when its animation or what listens to it disappearing fails. The error still
		// reaches the caller.
		try
		{
			if (animated)
			{
				await page.DisappearingAnimation();
			}
		}
		finally
		{
			try
			{
				page.SendDisappearing();
			}
			finally
			{
				RemovePopup(page, parentWindow, animated);
			}
		}
	}

	private void RemovePopup(PopupPage page, Window parentWindow, bool animated)
	{
		DetachFromWindow(page, page.Handler!, parentWindow);

		parentWindow.RemoveLogicalChild(page);
		InternalPopupStack.Remove(page);

		if (animated)
		{
			page.DisposingAnimation();
		}

		page.BindingContext = null;
		page.Behaviors.Clear();
#if NET9_0_OR_GREATER
		page.DisconnectHandlers();
#endif
	}

	protected virtual partial void AttachToWindow(PopupPage page, IViewHandler pageHandler, Window parentWindow);
	protected virtual partial void DetachFromWindow(PopupPage page, IViewHandler pageHandler, Window parentWindow);
}
