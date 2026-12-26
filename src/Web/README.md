# Vendora Web

A Blazor Interactive Server storefront for developers working on Vendora's frontend. It uses .NET 10 and MudBlazor to provide a catalog, product details, a cart, and login/registration backed by the API Gateway. The interface is in English.

> Web reads products, categories, availability and the cart from the backend through the API Gateway; there is no mock data. Orders (checkout) have no screen yet. The backend must be running (see the [backend guide](../../composes/README.md)).

## Run and explore

Docker Compose runs Web together with the backend at [http://localhost:5111](http://localhost:5111); see the [Compose guide](../../composes/README.md). No .NET SDK is needed for that.

To run Web from source while the backend stays in Compose, install the .NET SDK 10, then run from the **repository root**:

```sh
docker compose stop web   # frees port 5111
dotnet restore src/Web/Vendora.Web.csproj
dotnet run --project src/Web/Vendora.Web.csproj --launch-profile http
```

Start the backend first (the Gateway defaults to `http://127.0.0.1:8080/`, see `ApiGateway:BaseUrl` in [appsettings.json](appsettings.json)), then open [http://localhost:5111](http://localhost:5111). Register, sign in, browse products, open a product, choose a variant and add it to your cart.

The `http` profile sets the environment to `Development`. The `https` profile in [launchSettings.json](Properties/launchSettings.json) uses `https://localhost:7265` and `http://localhost:5111`; configure a development certificate if you choose HTTPS.

## Screens

| Route | Purpose | Guide |
| --- | --- | --- |
| `/`, `/home` | Newest products, categories, and store contact details | [Home](Features/Home/README.md) |
| `/products?category=…&q=…` | Product list with category filter, search, and paging | [Products](Features/Products/README.md) |
| `/products/{Id}` | Details, variants, image gallery, and quantity selection | [Products](Features/Products/README.md) |
| `/login`, `/dang-nhap` | Login form; creates the session | [Authentication](Features/Authentication/README.md) |
| `/register`, `/dang-ky` | Registration form (name, email, phone, password) | [Authentication](Features/Authentication/README.md) |
| `/verify-email?userId=…&token=…` | Opened from the verification email; a "Verify email" button confirms the address | [Authentication](Features/Authentication/README.md) |
| `/not-found`, `/Error` | Recovery pages for 404/500 errors | [Shared UI](Components/UI/README.md) |

## Structure and integrations

| Location | Responsibility |
| --- | --- |
| [Program.cs](Program.cs) | Registers Blazor, MudBlazor, themes, and the Gateway client/session/cart services |
| `Gateway/` | `GatewayClient` (all backend HTTP calls), `UserSession` (tokens), `CartState`, response contracts |
| `Features/` | Screens, state, validation, and interactions grouped by feature |
| `Components/UI/` | Shared presentation components |
| `Components/Theming/` | MudBlazor providers, palettes, and theme state |
| `Components/Layout/` | `MainLayout` (header, footer, bottom navigation on phones) for the store, plus the layouts for status and account forms |
| `wwwroot/` | CSS, JavaScript, fonts, and logos |

All data comes from the API Gateway through `GatewayClient` (`/api/products`, `/api/categories`, `/api/auth/*`, `/api/carts/*`, `/api/products/batch`). Errors use the backend's `{ code, message, type }` body and the message is shown to the user.

Sign-in stores the access and refresh tokens in the browser's protected session storage (per tab) through `UserSession`; the access token is sent as a `Bearer` header on cart calls. The backend has no refresh endpoint, so when a token expires (or the API answers 401) the user is signed out. Because the session lives in the browser, `App.razor` renders without prerendering (`InteractiveServerRenderMode(prerender: false)`). The cart is read from and written to the Cart service; product names and prices in the cart are looked up through `POST /api/products/batch`.

## Themes and shared components

`App.razor` renders `Routes` and `HeadOutlet` in Interactive Server mode without prerendering. `Routes` contains one `AppProviders` instance for themes, popovers, dialogs, and snackbars. System/Light/Dark themes are synchronized through `ThemeState` and `theme.js`; the browser key `vendora-theme` stores the appearance preference.

`wwwroot/app.css` holds every color, size, and motion value plus the shared classes; feature CSS isolation handles screen composition and never writes a color. The font is Roboto Flex, hosted locally. `shapes.js` draws the shapes behind the product photos and `motion.js` plays closing motion and stores the "moving background" preference (`vendora-motion`). Read the [UI guide](Components/UI/README.md) before reusing or adding components.

## Verification when making changes

Build from the repository root:

```sh
dotnet build src/Web/Vendora.Web.csproj
```

Manually check compact/wide windows, light/dark/system themes, keyboard operation, navigation, empty results, and an unavailable Gateway. Feature READMEs list additional scenarios. There are no automated tests for Web.

[Back to the project overview](../../README.md).

## Footer and store details

The storefront footer reads business details from the `Store` section of [appsettings.json](appsettings.json) (`Hotline`, `Email`, `Hours`, `LegalName`, `TaxId`, `Address`, `Facebook`, `Zalo`, `TikTok`, `Description`). Empty values are not rendered. Keep `Store:ShowPolicyLinks` set to `false` until the support and policy pages exist, so the footer never links to a 404.

## Who sees what

Everyone has the account menu (language, theme, moving background); guests find Sign in and Register there. Customers also see the cart. `Admin` and `Employee` accounts do not shop: the cart button, add-to-cart buttons, and `/cart` are hidden for them, and the product page offers an admin link instead. Web has no HTTP authentication scheme, so route access is enforced by `AuthorizeRouteView` (see [Admin](Features/Admin/README.md)).

## Languages

The UI is in English by default, with Vietnamese as an option (in the account menu, and next to the theme menu on the sign-in pages).

- Write UI text in English and wrap it: `@L["Add product"]` in Razor (`L` is injected by the `_Imports.razor` files), `L["Deleted {0}", name]` for values, and `Text.Get("…")` in services. Validation attributes use `ErrorMessageResourceType = typeof(ValidationText)`.
- Add the Vietnamese translation to `Localization/SharedResource.vi.resx` with the English text as the `name`. A missing entry falls back to English.
- The choice is stored in the `.AspNetCore.Culture` cookie by `/culture/set?culture=vi&redirectUri=/…`, which reloads the page because a Blazor circuit keeps the culture it started with.
- Store details in the `Store` config section (description, opening hours, address) are shown as written; they are not translated.
