# Account

The signed-in user's profile and a customer's address book. Data comes from `/api/users/me` and `/api/users/me/addresses` through [GatewayClient](../../Gateway/GatewayClient.cs), not from the access token.

## Current behavior

| Route | Who | Behavior |
| --- | --- | --- |
| `/account` | Everyone who is signed in | Change the name and phone number. The email is used to sign in, so it cannot be changed here |
| `/account/addresses` | `Customer` | Add, edit and delete addresses and choose the default one, which comes first |

- Phone numbers can be typed with spaces, dots or dashes. [PhoneFormatter](../../Gateway/PhoneFormatter.cs) removes them before sending, because the API only takes digits, and shows Vietnamese mobile numbers as `0901 234 567`.
- An address book holds 10 addresses. When it is full, the page says so and the add button is off, here and at checkout.
- Deleting has an Undo for 5 seconds. The API cannot restore an address, so Undo adds it again and makes it the default if it was.
- The form has no district, as Vietnamese addresses no longer use one. An address that has one keeps it when it is edited.

## Source layout

| File | Responsibility |
| --- | --- |
| [AccountLayout.razor](AccountLayout.razor) | The menu beside the pages; staff only have the profile, so they see no menu |
| [ProfilePage.razor](ProfilePage.razor) | The profile form |
| [AddressBookPage.razor](AddressBookPage.razor) | The list of addresses |
| [AddressDialog.razor](AddressDialog.razor) | The form for one address, shared with [checkout](../Orders/README.md) |
| [AddressSummary.razor](AddressSummary.razor), [AddressText.cs](AddressText.cs) | How an address is written |

## Verification when making changes

Build using the [Web instructions](../../README.md#verification-when-making-changes). Manually check empty and invalid fields, a full address book, Undo for the default address, a staff account, and phones.

[Orders](../Orders/README.md) · [Authentication](../Authentication/README.md) · [Web](../../README.md).
