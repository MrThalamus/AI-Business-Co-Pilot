using System.Runtime.CompilerServices;

// So tests can exercise NegotiationService's internal ComputeNextCounterOffer directly — the
// concession curve is pure and deterministic, and testing it through ProcessOfferAsync's full DB
// round trip for every round/fraction combination would be slower and less precise than calling it.
//Check out 

[assembly: InternalsVisibleTo("Dordam.UnitTests")]
