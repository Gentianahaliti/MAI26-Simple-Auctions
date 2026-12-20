# E4 Test Summary: My Bids

## Requirement

`GET /api/auctions/my-bids` requires a session and lists each auction the
signed-in user has bid on once, including ended auctions.

## Checks

- **Unit:** `PersonalAuctionEndpointTests` checks that the handler requires a
  session and uses its user ID instead of a `userId` query parameter.
- **Integration/API:** `AuctionListIntegrationTests` checks HTTP 401 without a
  session, active and ended auctions, duplicate bids, another bidder's auction,
  and an attempted `userId` query override.
- **Manual HTTP:** without login the endpoint returned 401; the seeded bidder
  received IDs `1,5,8`, once each, even with another user's ID in the query.

## Results

The combined E1-E4 targeted run passed: 20 passed, 0 failed, 0 skipped.
The complete solution passed: 175 passed, 0 failed, 0 skipped.
Tests used an isolated local MySQL 8.4 database, not the school database.
