# GameStore API

[![CI](https://github.com/MustafaMahmood225/GameStore.API/actions/workflows/ci.yml/badge.svg)](https://github.com/MustafaMahmood225/GameStore.API/actions/workflows/ci.yml)

A small REST API for managing a video game catalogue, built to learn .NET.

## Tech stack
- .NET 10, ASP.NET Core minimal APIs
- Entity Framework Core with PostgreSQL 17 (running in Docker)
- JWT bearer authentication with role-based authorization (User and Admin)
- Passwords hashed with ASP.NET Core Identity's `PasswordHasher`
- Serilog for logging (console + daily log files)
- Scalar for interactive API docs
- xUnit for unit tests, run against an in-memory SQLite database (fast, no Docker needed)

## Getting started

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (runs the PostgreSQL database)

### 1. Start the database
```bash
docker run --name gamestore-db -e POSTGRES_PASSWORD=<a-password> -e POSTGRES_DB=gamestore -p 5432:5432 -v gamestore-data:/var/lib/postgresql/data --restart unless-stopped -d postgres:17
```

- Use letters and numbers only for the password; `;`, `$` and quotes cause problems in connection strings and shells.
- The data lives in the `gamestore-data` volume, so it survives the container being stopped or removed.
- `--restart unless-stopped` starts the database again whenever Docker starts.
- The password is only applied the first time the volume is created. To change it later, use `ALTER USER postgres PASSWORD '...';` in psql.

### 2. Set the secrets and run
```bash
git clone https://github.com/MustafaMahmood225/GameStore.Api.git
cd GameStore.Api
dotnet user-secrets set "ConnectionStrings:GameStore" "Host=localhost;Port=5432;Database=gamestore;Username=postgres;Password=<the same password>" --project GameStore.Api
dotnet user-secrets set "Jwt:Key" "<a random string of at least 32 characters>" --project GameStore.Api
dotnet user-secrets set "Admin:Username" "<the username you will register>" --project GameStore.Api
dotnet run --project GameStore.Api
```

- `ConnectionStrings:GameStore` is **required**. `appsettings.json` only holds the connection string without a password.
- `Jwt:Key` is **required**. It signs the login tokens. The app refuses to start if it is missing
  or shorter than 32 bytes. One way to generate one: `openssl rand -base64 48`.
- `Admin:Username` is optional. On startup, the user with this username is promoted to Admin.
  Without it nobody can create, edit or delete games. Register that user, then **restart the app**
  so the promotion runs.
- User secrets are stored outside the repo, so they are never committed.

The database tables are created by EF Core migrations automatically on startup, and five genres are seeded
(Fighting, RPG, Platformer, Racing, Sports).

If the app fails at startup with `Failed to connect to [::1]:5432`, the database isn't running:
start Docker Desktop, then `docker start gamestore-db`.

In Development, interactive API docs are available at `http://localhost:5250/scalar`.

## Endpoints
| Method | Route | Description | Auth | Success |
|---|---|---|---|---|
| POST | /auth/register | Create an account (always role User) | None | 201 |
| POST | /auth/login | Log in and get a JWT | None | 200, with `{ "token": "..." }` |
| GET | /games | List games (paged, with optional search, filter and sort, see below) | None | 200 |
| GET | /games/{id} | Get one game | None | 200 |
| POST | /games | Create a game | Admin | 201, with a `Location` header |
| PUT | /games/{id} | Update a game | Admin | 204 |
| DELETE | /games/{id} | Delete a game | Admin | 204 |
| GET | /genres | List all genres (cached for 10 minutes) | None | 200 |
| POST | /orders | Place an order (optional `Idempotency-Key` header) | Logged in | 201, with a `Location` header |
| GET | /orders | List your own orders, newest first | Logged in | 200 |
| GET | /orders/{orderId} | Get one of your own orders | Logged in | 200 |
| POST | /orders/{orderId}/cancel | Cancel one of your own orders and return its stock | Logged in | 204 |

### Listing games

`GET /games` supports paging, searching, filtering and sorting through optional query parameters:

| Parameter | Type | Default | Description |
|---|---|---|---|
| `page` | int | 1 | Page number. Values below 1 become 1 |
| `pageSize` | int | 10 | Games per page. Limited to 1 to 50 |
| `name` | text | none | Returns games whose name contains this text (not case-sensitive) |
| `genreId` | int | none | Returns only games in this genre |
| `sortBy` | text | Id order | `name` (A to Z), `releaseDate` (oldest first) or `price` (cheapest first). Not case-sensitive. Games with the same value are ordered by Id. Any other value uses the default order |

The parameters can be combined:

```
GET /games?name=mario&genreId=3&sortBy=price&page=1&pageSize=5
```

`Name` and `ReleaseDate` are indexed, including a combined genre + release date index, so sorting stays fast on large tables.

The response includes the games plus paging information:

```json
{
  "items": [
    { "id": 8, "name": "Street Fighter II", "genre": "Fighting", "price": 14.99, "stock": 12, "releaseDate": "1991-02-06" }
  ],
  "page": 1,
  "pageSize": 10,
  "totalCount": 20,
  "totalPages": 2
}
```

`totalCount` and `totalPages` describe the results after filtering, not the whole table.
A page past the last one returns an empty `items` list.

### Getting, creating and updating a game

`GET /games/{id}` and `POST /games` return a single game. Note that it contains the genre's **id**
(`genreId`), while the list above shows the genre's **name** (`genre`):

```json
{ "id": 8, "name": "Street Fighter II", "genreId": 1, "price": 14.99, "stock": 12, "releaseDate": "1991-02-06" }
```

`POST /games` and `PUT /games/{id}` take this body:

```json
{ "name": "Street Fighter II", "genreId": 1, "price": 14.99, "stock": 12, "releaseDate": "1991-02-06" }
```

Rules: `name` is required and at most 50 characters, `price` must be between 0.01 and 1000,
`stock` must be 0 or more (the database also enforces this with a check constraint; if it is left out it becomes 0),
and `genreId` must be an existing genre.

### Placing, viewing and cancelling orders

`POST /orders` takes the games and quantities:

```json
{ "items": [ { "gameId": 8, "quantity": 2 } ] }
```

and returns the new order:

```json
{
  "id": 3,
  "createdAt": "2026-12-15T09:05:43.893155Z",
  "status": "Placed",
  "total": 29.98,
  "items": [
    { "gameId": 8, "gameName": "Street Fighter II", "quantity": 2, "unitPrice": 14.99 }
  ]
}
```

- The request has no prices and no user: prices come from the database and the user comes from the token, so neither can be faked.
- Each game's price is copied into the order (`unitPrice`), so later price changes don't rewrite old orders.
- Each game's stock is checked and lowered by one SQL `UPDATE` (`... WHERE "Stock" >= quantity`), so two buyers can never both get the last copy. The stock changes and the new order are saved in one transaction: all of it or none of it.
- To retry safely, send an `Idempotency-Key` header with a new GUID for each order, and the same GUID when retrying it. A repeated key returns the first order instead of creating another, even when both requests arrive at the same moment. Keys are per user, and a failed order doesn't use up its key.
- `POST /orders/{orderId}/cancel` marks the order `Cancelled` and puts its stock back, in one transaction. Cancelling it again returns 409, even when both cancels arrive at the same moment (PostgreSQL's `xmin` row version detects the clash).
- Rules: `items` must have at least one line, and each `quantity` must be at least 1.
- `GET /orders` and `GET /orders/{orderId}` only ever return your own orders. Someone else's order returns 404, exactly like one that doesn't exist.

## Authentication and roles

### 1. Register

`POST /auth/register` with:

```json
{ "username": "player1", "password": "at-least-10-characters" }
```

The username must be at most 50 characters and unique. The password must be 10 to 100 characters.
Passwords are stored only as salted hashes, never as plain text. New accounts always get the
**User** role; the request cannot choose a role.

### 2. Log in

`POST /auth/login` with the same body returns a token:

```json
{ "token": "eyJhbGciOi..." }
```

The token is valid for 60 minutes.

### 3. Send the token

Add this header to every request that needs authorization:

```
Authorization: Bearer <token>
```

The API doesn't remember logins between requests, so the header is needed every time.

### Roles

| Role | Can do |
|---|---|
| User | Read games and genres, place orders, and see and cancel their own orders |
| Admin | Everything a User can, plus create, edit and delete games |

The first Admin is set with the `Admin:Username` user secret (see Getting started). The role is
stored inside the token, so after a user's role changes they must **log in again** to get a token
with the new role.

## Error responses

| Situation | Status | Body |
|---|---|---|
| A query value that isn't a number, e.g. `?genreId=abc` | 400 | Problem details JSON (`"title": "Invalid request"`) |
| Broken JSON in a POST or PUT body | 400 | Problem details JSON (`"title": "Invalid request"`) |
| A body rule is broken (empty name, name too long, price out of range, password too short, quantity below 1, empty items list) | 400 | Validation problem JSON with an `errors` list naming the field |
| `genreId` doesn't exist on POST or PUT | 400 | A message: `Genre with id X does not exist.` |
| No token, or an invalid or expired one, on POST, PUT or DELETE `/games` | 401 | Empty |
| Logged in, but not an Admin, on POST, PUT or DELETE `/games` | 403 | Empty |
| Wrong username or password on login | 401 | Empty (the same for both, so usernames can't be guessed) |
| Username already taken on register | 409 | A message: `user already exists` |
| No game with that id on GET, PUT or DELETE | 404 | Problem details JSON |
| `gameId` doesn't exist on POST `/orders` | 400 | A message: `Game with id X not found.` |
| Not enough stock on POST `/orders` | 409 | A message: `Not enough stock for game <name>.` |
| Cancelling an order that is already cancelled | 409 | A message: `Order is already cancelled.` |
| No token, or an invalid or expired one, on any `/orders` endpoint | 401 | Empty |
| An order that doesn't exist, or belongs to someone else | 404 | Problem details JSON |

The authorization check runs before the endpoint, so a User who sends `PUT /games/999` gets 403,
not 404.

Example:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Invalid request",
  "status": 400,
  "detail": "One or more request values are invalid."
}
```

## Running the tests

From the repo root:

```bash
dotnet test
```

The tests in `GameStore.Api.Tests` cover `GamesService`: paging limits, name search, genre
filtering, and the create, update and delete outcomes. Each test gets its own fresh in-memory
SQLite database, so tests don't need Docker, never touch the PostgreSQL database, and never affect each other.
Because they run on SQLite, PostgreSQL-specific behaviour (such as case-sensitive `LIKE`,
row locks and the `xmin` version check on orders) is not covered by these tests.

## Project structure

| Folder | Contains |
|---|---|
| `GameStore.Api/Endpoints` | Route definitions. They read the request and choose the status code |
| `GameStore.Api/Auth` | JWT settings, `TokenService`, the `Roles` and `Policies` names, and the GetUserId() helper |
| `GameStore.Api/Services` | `GamesService` and `OrdersService`: queries, rules and logging, with no HTTP code |
| `GameStore.Api/Dtos` | The shapes of request and response bodies |
| `GameStore.Api/Models` | The database entities (`Game`, `Genre`, `User`, `Order`, `OrderItem`) |
| `GameStore.Api/Data` | The EF Core `DbContext`, migrations, seeding and the admin promotion |
| `GameStore.Api/ExceptionHandlers` | Turns unreadable requests into 400 responses instead of 500 |
| `GameStore.Api.Tests` | xUnit unit tests |

## Logs
Written to `logs/gamestore-<date>.log` and the console, with one summary line per request
(for example `HTTP GET /games responded 200 in 12.3 ms`).