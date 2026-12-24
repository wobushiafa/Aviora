using Avalonia;
using Avalonia.Controls;

namespace Aviora.Controls;

/// <summary>
/// Coordinates shared-element (hero) departures for a closing container subtree so in-place
/// <see cref="HeroShuttleMode.Direct"/> flights and container close transitions finish at a single
/// synchronized completion point.
/// </summary>
/// <remarks>
/// Call <see cref="Begin(Visual?)"/> (or <see cref="HeroHost.BeginCoordinatedDeparture(Visual)"/>)
/// before hiding a modal, drawer, or custom overlay, keep <see cref="DirectFlightControls"/> visible
/// until the close transition finishes, then call <see cref="Complete"/> (or <see cref="Dispose"/>)
/// in the same UI frame that hides the container.
/// </remarks>
public sealed class HeroDepartureSession : IDisposable
{
    private static readonly IReadOnlyList<Control> EmptyControls = [];

    private readonly List<IHeroParticipant> _participants;
    private readonly List<Control> _directFlightControls;
    private bool _isCompleted;

    private HeroDepartureSession(
        List<IHeroParticipant> participants,
        List<Control> directFlightControls,
        TimeSpan maxDirectFlightDuration,
        bool isCompleted)
    {
        _participants = participants;
        _directFlightControls = directFlightControls;
        MaxDirectFlightDuration = maxDirectFlightDuration;
        _isCompleted = isCompleted;
    }

    /// <summary>Gets whether any departing hero in this session started an in-place direct flight.</summary>
    public bool HasDirectFlights => _directFlightControls.Count > 0;

    /// <summary>Gets the longest duration among coordinated direct flights in this session.</summary>
    public TimeSpan MaxDirectFlightDuration { get; private set; }

    /// <summary>Gets the controls currently animating in-place as direct hero flights in this session.</summary>
    public IReadOnlyList<Control> DirectFlightControls =>
        _directFlightControls.Count == 0 ? EmptyControls : _directFlightControls;

    /// <summary>Gets whether <see cref="Complete"/> has already finished this session.</summary>
    public bool IsCompleted => _isCompleted;

    /// <summary>
    /// Begins a coordinated hero departure session for all hero participants under <paramref name="scope"/>.
    /// </summary>
    /// <param name="scope">The root visual of the closing container or presenter.</param>
    /// <returns>A session coordinating all departing heroes discovered under <paramref name="scope"/>.</returns>
    public static HeroDepartureSession Begin(Visual? scope) => Begin(scope, filterHost: null);

    internal static HeroDepartureSession Begin(Visual? scope, HeroHost? filterHost)
    {
        if (scope is null)
        {
            return new HeroDepartureSession([], [], TimeSpan.Zero, isCompleted: true);
        }

        List<IHeroParticipant> participants = [];
        HeroParticipantHelpers.CollectParticipantsInScope(scope, filterHost, participants);
        if (participants.Count == 0)
        {
            return new HeroDepartureSession(participants, [], TimeSpan.Zero, isCompleted: true);
        }

        List<Control> directControls = [];
        TimeSpan maxDuration = TimeSpan.Zero;
        HeroDepartureSession session = new(participants, directControls, TimeSpan.Zero, isCompleted: false);

        for (int i = 0; i < participants.Count; i++)
        {
            IHeroParticipant participant = participants[i];
            if (participant.BeginCoordinatedDeparture(session, out TimeSpan flightDuration))
            {
                directControls.Add(participant.Control);
                if (flightDuration > maxDuration)
                {
                    maxDuration = flightDuration;
                }
            }
        }

        session.MaxDirectFlightDuration = maxDuration;
        return session;
    }

    /// <summary>
    /// Completes the departure session, atomically finalizing any remaining coordinated direct flights,
    /// applying deferred compositor transform resets, and restoring placeholder visibility.
    /// </summary>
    public void Complete()
    {
        if (_isCompleted)
        {
            return;
        }

        _isCompleted = true;
        for (int i = 0; i < _participants.Count; i++)
        {
            _participants[i].EndCoordinatedDeparture(this);
        }

        _participants.Clear();
    }

    /// <inheritdoc />
    public void Dispose() => Complete();
}
