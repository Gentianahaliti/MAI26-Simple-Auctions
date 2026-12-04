namespace SimpleAuctions.Models;

// IsAdmin: behörighet för admin-åtgärder (t.ex. att avbryta en pågående
// auktion, A3). Värdet sätts direkt i databasen (is_admin = 1); API:et
// har avsiktligt ingen endpoint för att ge bort admin-roll.
public record User(int Id, string Email, string FirstName, string LastName, string PasswordHash, bool IsAdmin);
