# E3 Test Summary: My Auctions

## Requirement

`GET /api/auctions/mine` requires a session and lists the signed-in seller's
auctions, including upcoming and ended auctions with or without bids.

## Checks

- **Unit:** `PersonalAuctionEndpointTests` checks that the handler requires a
  session and uses its user ID instead of a `userId` query parameter.
- **Integration/API:** `AuctionListIntegrationTests` checks HTTP 401 without a
  session and checks the signed-in seller's upcoming, ended, and cancelled
  auctions while excluding another seller's auction.
- **Manual HTTP:** without login the endpoint returned 401; after signing in
  as the seeded seller it returned auction IDs `1,3,5,7`.

## Results

The combined E1-E4 targeted run passed: 20 passed, 0 failed, 0 skipped.
The complete solution passed: 175 passed, 0 failed, 0 skipped.
Tests used an isolated local MySQL 8.4 database, not the school database.
