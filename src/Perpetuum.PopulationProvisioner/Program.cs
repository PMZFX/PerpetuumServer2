namespace Perpetuum.PopulationProvisioner;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        using CancellationTokenSource cancellation = new();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };

        try
        {
            CommandLineOptions commandLine = CommandLineOptions.Parse(args);
            if (commandLine.ShowHelp)
            {
                WriteHelp();
                return 0;
            }

            PopulationProvisioningOptions options = commandLine.Provisioning;
            IReadOnlyList<PopulationIdentity> identities = options.BuildIdentities();
            if (options.DryRun)
            {
                Console.WriteLine(
                    $"Dry run: {identities.Count} ordinary character(s) for {options.Host}:{options.Port}");
                foreach (PopulationIdentity identity in identities)
                {
                    Console.WriteLine($"  {identity.Index}: {identity.Email} -> {identity.Nick}");
                }

                Console.WriteLine(
                    $"Wizard: race={options.Wizard.RaceId} school={options.Wizard.SchoolId} " +
                    $"major={options.Wizard.MajorId} spark={options.Wizard.SparkId}");
                Console.WriteLine("No network connection, account, character, or manifest was created.");
                return 0;
            }

            string? password = options.PasswordFile == null
                ? Environment.GetEnvironmentVariable(options.PasswordEnvironmentVariable)
                : await ReadPasswordFileAsync(options.PasswordFile, cancellation.Token);
            if (string.IsNullOrEmpty(password))
            {
                string source = options.PasswordFile == null
                    ? $"Environment variable '{options.PasswordEnvironmentVariable}'"
                    : $"Password file '{options.PasswordFile}'";
                throw new PopulationProvisioningException(
                    $"{source} must contain the account password. Passwords are intentionally not " +
                    "accepted as command-line arguments or manifest fields.");
            }

            P36OrdinaryCharacterGateway gateway = new(
                options.Host,
                options.Port,
                TimeSpan.FromSeconds(options.TimeoutSeconds));
            PopulationManifestStore manifestStore = new(options.ManifestPath);
            PopulationProvisioningRunner runner = new(gateway, manifestStore);

            PopulationManifest manifest = await runner.RunAsync(
                options,
                password,
                character => Console.WriteLine(
                    $"character={character.CharacterId} nick={character.Nick} " +
                    $"accountCreated={character.AccountCreated} characterCreated={character.CharacterCreated}"),
                cancellation.Token);

            Console.WriteLine(
                $"Provisioned {manifest.Characters.Count} manifest character(s); " +
                $"secret-free manifest: {Path.GetFullPath(options.ManifestPath)}");
            return 0;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Population provisioning cancelled.");
            return 2;
        }
        catch (PopulationProvisioningException exception)
        {
            Console.Error.WriteLine($"Population provisioning failed: {exception.Message}");
            return 1;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"Population provisioning failed unexpectedly: {exception}");
            return 1;
        }
    }

    private static async Task<string> ReadPasswordFileAsync(
        string path,
        CancellationToken cancellationToken)
    {
        try
        {
            return (await File.ReadAllTextAsync(path, cancellationToken)).Trim();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new PopulationProvisioningException(
                $"Could not read password file '{path}'.",
                exception);
        }
    }

    private static void WriteHelp()
    {
        Console.WriteLine("Perpetuum P36.8 ordinary-character population provisioner");
        Console.WriteLine();
        Console.WriteLine("Creates one normal account and one normal school character per identity through");
        Console.WriteLine("the stock encrypted relay protocol. It never uses admin handlers or SQL writes.");
        Console.WriteLine();
        Console.WriteLine("Options:");
        Console.WriteLine("  --host HOST                 Relay host (default 127.0.0.1)");
        Console.WriteLine("  --port PORT                 Relay port (default 17800)");
        Console.WriteLine("  --count N                   Characters, 1-1000 (default 1)");
        Console.WriteLine("  --start-index N             First generated index (default 1)");
        Console.WriteLine("  --email-prefix TEXT         Email local-part prefix");
        Console.WriteLine("  --email-domain DOMAIN       Email domain (default bots.invalid)");
        Console.WriteLine("  --nick-prefix TEXT          Character nick prefix");
        Console.WriteLine("  --number-width N            Zero-padded suffix width (default 4)");
        Console.WriteLine("  --race-id N                 Positive wizard race ID");
        Console.WriteLine("  --school-id N               Positive normal-school ID; zero is forbidden");
        Console.WriteLine("  --major-id N                Positive wizard major ID");
        Console.WriteLine("  --spark-id N                Positive wizard spark ID");
        Console.WriteLine("  --manifest PATH             Secret-free resumable result manifest");
        Console.WriteLine("  --password-env NAME         Password environment variable name");
        Console.WriteLine("  --password-file PATH        Read password from a mounted local secret file");
        Console.WriteLine("  --timeout-seconds N         Per-request timeout, 1-300");
        Console.WriteLine("  --dry-run                   Validate and print identities without connecting");
        Console.WriteLine("  --help                      Show this help");
    }
}
