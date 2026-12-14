using AndroidX.Activity;

namespace MPowerKit.Popups;

/// <summary>
/// Gives Android's Back to an open popup before the activity it covers. MAUI's OnBackPressed
/// lifecycle event is only raised by its own activity class, so an app that embeds MAUI in other
/// activities never gets it.
/// </summary>
/// <param name="popupService">The service that shows the popup.</param>
/// <param name="page">The popup.</param>
internal sealed class PopupBackCallback(PopupService popupService, PopupPage page) : OnBackPressedCallback(true)
{
    public override async void HandleOnBackPressed()
    {
        // Nothing awaits this, so an error that got out of here would end the app.
        try
        {
            // A popup on its way out takes the press too, so a second Back during its animation
            // does not reach what is underneath.
            if (page.IsClosing || page.SendBackButtonPressed()) return;

            await popupService.HidePopupAsync(page);
        }
        catch (Exception ex)
        {
            Android.Util.Log.Error(nameof(PopupService), $"Back failed to close {page.GetType().Name}: {ex}");
        }
    }
}
