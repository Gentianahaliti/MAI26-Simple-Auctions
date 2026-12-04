namespace SimpleAuctions.Models;

// En rad i prisklasstabellen bid_raise_classes (se script.sql).
// Regler: "Minsta höjning bestäms av en fast tabell per prisklass".
// Bud där det högsta beloppet ligger under UpperBound kräver en
// höjning med minst MinRaise.
public record RaiseClass(decimal UpperBound, decimal MinRaise);
