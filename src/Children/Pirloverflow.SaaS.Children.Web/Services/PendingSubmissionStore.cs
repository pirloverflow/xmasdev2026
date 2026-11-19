using Microsoft.JSInterop;
using Pirloverflow.SaaS.Children.Web.Clients;

namespace Pirloverflow.SaaS.Children.Web.Services;

public sealed class PendingSubmissionStore(IJSRuntime jsRuntime)
{
    private IJSObjectReference? _module;

    public async ValueTask<PendingLetterSubmission?> LoadAsync(CancellationToken cancellationToken = default)
    {
        var module = await GetModuleAsync(cancellationToken);
        return await module.InvokeAsync<PendingLetterSubmission?>("load", cancellationToken);
    }

    public async ValueTask SaveAsync(
        PendingLetterSubmission submission,
        CancellationToken cancellationToken = default)
    {
        var module = await GetModuleAsync(cancellationToken);
        await module.InvokeVoidAsync("save", cancellationToken, submission);
    }

    public async ValueTask ClearAsync(CancellationToken cancellationToken = default)
    {
        var module = await GetModuleAsync(cancellationToken);
        await module.InvokeVoidAsync("clear", cancellationToken);
    }

    private async ValueTask<IJSObjectReference> GetModuleAsync(CancellationToken cancellationToken)
    {
        _module ??= await jsRuntime.InvokeAsync<IJSObjectReference>(
            "import",
            cancellationToken,
            "./js/pendingSubmission.js");
        return _module;
    }
}
