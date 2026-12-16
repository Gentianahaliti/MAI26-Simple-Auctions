# E2 Test Summary: Auction Status Filtering

## Requirement

The auction list supports `active`, `upcoming`, `ended`, and `cancelled`.
The default is `active`; an unknown status returns HTTP 400.

## Checks

- **Unit:** `AuctionListValidationTests.UnknownStatusIsRejectedBeforeDatabaseAccess`
  checks invalid status validation. Existing `AuctionRulesTests.GetStatus_*`
  cover the four statuses, start/end boundaries, and cancellation precedence.
- **Integration/API:** `AuctionListIntegrationTests` checks each status, the
  active default, invalid status, and cancelled auctions in different time
  windows against MySQL through HTTP.
- **Manual HTTP:** the local seed data returned upcoming `4`, ended `8,5,6`,
  and cancelled `7`. The default active list was `3,2,1`; an unknown status
  returned 400.
- **Live HTTP smoke check (2026-12-16):** a read-only script requested the
  deployed API. The default and each valid status returned 200; an unknown
  status returned 400. This checked responses, not whether every returned
  auction had the correct status.

## Results

The combined E1-E4 targeted run passed: 20 passed, 0 failed, 0 skipped.
The complete solution passed: 175 passed, 0 failed, 0 skipped.
Automated tests and local manual checks used an isolated local MySQL 8.4
database, not the school database. The live smoke check only sent GET requests.
