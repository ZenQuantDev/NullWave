﻿// Usage: see BadgeIssue.Usage, or tools/BadgeIssuer/README.md.
// Example: NULLWAVE_BADGE_KEY=... dotnet run -- --keyid zenquant-2026-10 --badge founder --key-hash <hex> --fingerprint NW-xxxx-xxxx-xxxx --issuer ZenQuant [--days 365]

class Program
{
    static int Main(string[] args) =>
        BadgeIssue.Run(args, Environment.GetEnvironmentVariable, Console.Out, Console.Error);
}
