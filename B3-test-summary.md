# B3 Test Summary

## Requirement

Creating an auction requires a category from the fixed list: `Bilar`,
`Yrkesfordon`, `Sportbil`, or `Personbil`. Although the vehicle groups
overlap, these are four distinct choices.

## Implementation

The API rejects missing or invalid categories with HTTP 400. Category
matching ignores case and surrounding whitespace. The API values map to
the database names `bilar`, `yrkesfordon`, `sportbilar`, and `personbil`.
The vehicle and auction are saved in one transaction, and auction responses
include the category.

The schema seeds `personbil` separately with no configured minimum price.
The B3 migration makes `min_start_price` nullable and adds the category
without changing an existing `personbil` price. B3 does not implement B7's
minimum-price rule. Select the intended database before running the migration.

## Automated tests

All tests passed on the B3 worktree based on `origin/dev` at `9b62c2b`:
**161 passed, 0 failed, 0 skipped**.

- `simple-auctions-main.Tests/Unit/VehicleCategoryRuleTests.cs`: valid,
  missing and invalid categories, including normalization and mapping.
- `simple-auctions-main.Tests/AuctionApiTests.cs`: HTTP 201 for each valid
  category and HTTP 400 for missing or invalid categories.
- `simple-auctions-main.Tests/Integration/VehicleCategoryIntegrationTests.cs`:
  saves each category in MySQL and verifies the vehicle, auction and
  category returned by repository reads.
- The full suite includes the three previously skipped auction creation
  integration tests, now enabled and passing.

The tests used a disposable local MySQL 8.4 container at
`127.0.0.1:3307/simple_auctions`, not the school database.

## Migration verification

On disposable local databases with the old NOT NULL schema, the migration
was run twice. It added a missing `personbil` row with a NULL minimum,
preserved an existing `personbil` price, and made the column nullable.

## Manual HTTP verification

The API was started locally against the disposable MySQL database. A test
user was registered and signed in before sending auction creation requests:

| Category | Result |
| --- | --- |
| `Bilar` | 201 Created |
| `Yrkesfordon` | 201 Created |
| `Sportbil` | 201 Created |
| `Personbil` | 201 Created |
| `Motorcykel` | 400 Bad Request |
| Missing | 400 Bad Request |

## Delivery

The changes and tests are saved, uncommitted, in the separate `B3-dev-ready`
worktree. No commit or push has been made. The school database has not been
modified; its migration must be applied before deploying this version.
