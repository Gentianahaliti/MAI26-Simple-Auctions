# E1 Test Summary: Auction Sorting

## Requirement

The auction list defaults to active auctions ordered newest first. It supports
`newest`, `endingSoon`, `priceLow`, `priceHigh`, and `mostBids`; an unknown
sort returns HTTP 400. Equal values are ordered by auction ID.

## Checks

- **Unit:** `AuctionListValidationTests.UnknownSortIsRejectedBeforeDatabaseAccess`
  verifies invalid sorting is rejected before connecting to the database.
- **Integration/API:** `AuctionListIntegrationTests` verifies active-only
  filtering, newest-first order, all sort options, price with and without bids,
  tie ordering, and HTTP 400 for an unknown sort.
- **Manual HTTP:** on the project's local seed data, the default order was
  `3,2,1`; `endingSoon` was `3,1,2`; `priceLow` was `1,2,3`;
  `priceHigh` was `3,2,1`; `mostBids` was `1,3,2`. An unknown sort returned 400.
- **Live HTTP smoke check (2026-12-16):** a read-only script requested the
  deployed API. The default and all five valid sort options returned 200; an
  unknown sort returned 400. Only one active auction was present, so the
  sorting order could not be verified against multiple auctions.

## Results

The combined E1-E4 targeted run passed: 20 passed, 0 failed, 0 skipped.
The complete solution passed: 175 passed, 0 failed, 0 skipped.
Automated tests and local manual checks used an isolated local MySQL 8.4
database, not the school database. The live smoke check only sent GET requests.
