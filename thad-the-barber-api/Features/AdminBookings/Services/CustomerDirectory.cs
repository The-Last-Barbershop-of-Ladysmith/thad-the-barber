using ThadTheBarber.Api.Features.AdminBookings.Exceptions;
using ThadTheBarber.Api.Square.Models;
using ThadTheBarber.Api.Square.Services;

namespace ThadTheBarber.Api.Features.AdminBookings.Services;

/// <summary>
/// The shop's Square customers, for the owner's search and for naming the bookings on his calendar. Square can't search
/// customers by name, so the whole list is read and kept in memory for <see cref="CacheFor"/>, which a calendar and a
/// search typed a letter at a time would otherwise ask for again and again. A customer a booking needs that isn't in
/// the kept list (made in the Square app a moment ago) makes it read once more. Names and phones stay in memory only.
/// </summary>
public sealed class CustomerDirectory(ISquareService square, TimeProvider time)
{
    public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);

    private readonly Lock _gate = new();
    private Task<List<SquareCustomer>>? _read;
    private DateTimeOffset _readAt = DateTimeOffset.MinValue;

    /// <summary>
    /// Every customer. One read is shared by whoever asks while it runs, so it isn't tied to a single request's
    /// cancellation; a failed read is not kept.
    /// </summary>
    public async Task<List<SquareCustomer>> GetAllAsync(CancellationToken cancellationToken)
    {
        Task<List<SquareCustomer>> read;
        lock (_gate)
        {
            DateTimeOffset now = time.GetUtcNow();
            if (_read is null || _read.IsFaulted || _read.IsCanceled || now - _readAt >= CacheFor || now < _readAt)
            {
                _read = square.ListCustomersAsync(CancellationToken.None);
                _readAt = now;
            }

            read = _read;
        }

        return await read.WaitAsync(cancellationToken);
    }

    /// <summary>The customers with these ids that Square has; a customer missing from the kept list is looked for in a fresh read.</summary>
    public async Task<Dictionary<string, SquareCustomer>> GetByIdsAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken)
    {
        Dictionary<string, SquareCustomer> found = ToLookup(await GetAllAsync(cancellationToken), ids);
        if (found.Count < ids.Distinct().Count())
        {
            Forget();
            found = ToLookup(await GetAllAsync(cancellationToken), ids);
        }

        return found;
    }

    public async Task<SquareCustomer> GetByIdAsync(string id, CancellationToken cancellationToken)
    {
        Dictionary<string, SquareCustomer> found = await GetByIdsAsync([id], cancellationToken);
        return found.GetValueOrDefault(id) ?? throw new CustomerNotFoundException($"Square has no customer {id}.");
    }

    /// <summary>Forgets the kept list, so the next read sees a customer just created.</summary>
    public void Forget()
    {
        lock (_gate)
        {
            _read = null;
        }
    }

    private static Dictionary<string, SquareCustomer> ToLookup(List<SquareCustomer> customers, IReadOnlyCollection<string> ids)
    {
        HashSet<string> wanted = [.. ids];
        return customers.Where(customer => wanted.Contains(customer.Id)).ToDictionary(customer => customer.Id);
    }
}
