using System.Globalization;

namespace Perpetuum.PopulationProvisioner;

public sealed class CommandLineOptions
{
    public PopulationProvisioningOptions Provisioning { get; init; } = new();
    public bool ShowHelp { get; init; }

    public static CommandLineOptions Parse(string[] args)
    {
        string host = "127.0.0.1";
        int port = 17800;
        int count = 1;
        int startIndex = 1;
        string emailPrefix = "perpetuum-bot-";
        string emailDomain = "bots.invalid";
        string nickPrefix = "Autobot";
        int numberWidth = 4;
        int timeoutSeconds = 20;
        string manifestPath = "population-manifest.json";
        string passwordEnvironmentVariable = "PERPETUUM_POPULATION_PASSWORD";
        string? passwordFile = null;
        int raceId = 1;
        int schoolId = 1;
        int majorId = 1;
        int sparkId = 1;
        bool dryRun = false;
        bool showHelp = false;

        for (int index = 0; index < args.Length; index++)
        {
            string argument = args[index];
            switch (argument)
            {
                case "--host":
                    host = Next(args, ref index, argument);
                    break;
                case "--port":
                    port = ParseInt(Next(args, ref index, argument), argument);
                    break;
                case "--count":
                    count = ParseInt(Next(args, ref index, argument), argument);
                    break;
                case "--start-index":
                    startIndex = ParseInt(Next(args, ref index, argument), argument);
                    break;
                case "--email-prefix":
                    emailPrefix = Next(args, ref index, argument);
                    break;
                case "--email-domain":
                    emailDomain = Next(args, ref index, argument);
                    break;
                case "--nick-prefix":
                    nickPrefix = Next(args, ref index, argument);
                    break;
                case "--number-width":
                    numberWidth = ParseInt(Next(args, ref index, argument), argument);
                    break;
                case "--timeout-seconds":
                    timeoutSeconds = ParseInt(Next(args, ref index, argument), argument);
                    break;
                case "--manifest":
                    manifestPath = Next(args, ref index, argument);
                    break;
                case "--password-env":
                    passwordEnvironmentVariable = Next(args, ref index, argument);
                    break;
                case "--password-file":
                    passwordFile = Next(args, ref index, argument);
                    break;
                case "--race-id":
                    raceId = ParseInt(Next(args, ref index, argument), argument);
                    break;
                case "--school-id":
                    schoolId = ParseInt(Next(args, ref index, argument), argument);
                    break;
                case "--major-id":
                    majorId = ParseInt(Next(args, ref index, argument), argument);
                    break;
                case "--spark-id":
                    sparkId = ParseInt(Next(args, ref index, argument), argument);
                    break;
                case "--dry-run":
                    dryRun = true;
                    break;
                case "--help":
                case "-h":
                    showHelp = true;
                    break;
                default:
                    throw new PopulationProvisioningException($"Unknown argument '{argument}'.");
            }
        }

        PopulationProvisioningOptions provisioning = new()
        {
            Host = host,
            Port = port,
            Count = count,
            StartIndex = startIndex,
            EmailPrefix = emailPrefix,
            EmailDomain = emailDomain,
            NickPrefix = nickPrefix,
            NumberWidth = numberWidth,
            TimeoutSeconds = timeoutSeconds,
            ManifestPath = manifestPath,
            PasswordEnvironmentVariable = passwordEnvironmentVariable,
            PasswordFile = passwordFile,
            DryRun = dryRun,
            Wizard = new WizardSelection
            {
                RaceId = raceId,
                SchoolId = schoolId,
                MajorId = majorId,
                SparkId = sparkId
            }
        };

        if (!showHelp)
        {
            provisioning.Validate();
        }

        return new CommandLineOptions
        {
            Provisioning = provisioning,
            ShowHelp = showHelp
        };
    }

    private static string Next(string[] args, ref int index, string argument)
    {
        index++;
        if (index >= args.Length)
        {
            throw new PopulationProvisioningException($"Argument '{argument}' requires a value.");
        }

        return args[index];
    }

    private static int ParseInt(string value, string argument)
    {
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            throw new PopulationProvisioningException(
                $"Argument '{argument}' requires an integer, not '{value}'.");
        }

        return parsed;
    }
}
