using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ThadTheBarber.Api.Features.Contact.Models;
using ThadTheBarber.Api.Features.Contact.Services;
using ThadTheBarber.Api.Infrastructure.Headers.Middleware;
using ThadTheBarber.Api.Infrastructure.RateLimiting.Configuration;
using ThadTheBarber.Api.Infrastructure.Storage.Middleware;

namespace ThadTheBarber.Api.Features.Contact.Endpoints;

public static class ContactEndpoints
{
    public static IEndpointRouteBuilder MapContactEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapPost("/contact", SendMessageAsync)
            .WithName("SendContactMessage")
            .WithTags("Contact")
            .DisableAntiforgery()
            .AllowImageUpload(ContactImages.MaxRequestBytes)
            .NoStore()
            .RequireRateLimiting(RateLimitSetup.ContactPolicy);
        return api;
    }

    /// <summary>
    /// Saves the message (form fields <c>phone</c> and <c>message</c>, and up to <see cref="ContactImages.MaxCount"/>
    /// photos as files) and answers 201 with its id; <see cref="ContactRequest"/>'s attributes are checked before this
    /// runs. A file that isn't a JPEG, PNG, WebP or AVIF, is too big, or is one too many is 400 <c>invalid_image</c>; a
    /// message that can't be saved is 503 <c>contact_unavailable</c>.
    /// </summary>
    internal static async Task<Created<ContactReceipt>> SendMessageAsync(
        [FromForm] ContactRequest request,
        IFormFileCollection files,
        ContactService contact,
        CancellationToken cancellationToken) =>
        TypedResults.Created(
            (string?)null,
            await contact.SendAsync(request, await ContactImages.ReadAsync(files, cancellationToken), cancellationToken));
}
