# Belot

Bulgarian Belot in C# WinForms (.NET 8). You play South with a bot partner against two bots.

Bots: Easy (rules of thumb), Medium and Hard (Monte Carlo sampling + alpha-beta).

![Play](docs/play.png)

![Bidding](docs/bidding.png)

![End of a deal](docs/deal_end.png)

![Bot vs bot](docs/bot_vs_bot.png)

## Run

```sh
dotnet run --project src/Belot.WinForms
```

## Tests

```sh
dotnet test
```

Bot vs bot matches are in Game > Bot vs bot.
