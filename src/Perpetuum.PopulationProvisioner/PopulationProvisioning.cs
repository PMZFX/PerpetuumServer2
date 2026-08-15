using System.Net.Mail;

namespace Perpetuum.PopulationProvisioner;

public sealed class PopulationProvisioningOptions
{
    public string Host { get; init; } = "127.0.0.1";
    public int Port { get; init; } = 17800;
    public int Count { get; init; } = 1;
    public int StartIndex { get; init; } = 1;
    public string EmailPrefix { get; init; } = "perpetuum-bot-";
    public string EmailDomain { get; init; } = "bots.invalid";
    public string NickPrefix { get; init; } = "Autobot";
    public int NumberWidth { get; init; } = 4;
    public int TimeoutSeconds { get; init; } = 20;
    public string ManifestPath { get; init; } = "population-manifest.json";
    public string PasswordEnvironmentVariable { get; init; } = "PERPETUUM_POPULATION_PASSWORD";
    public string? PasswordFile { get; init; }
    public bool DryRun { get; init; }
    public WizardSelection Wizard { get; init; } = new();

    public IReadOnlyList<PopulationIdentity> BuildIdentities()
    {
        Validate();

        List<PopulationIdentity> identities = new(Count);
        for (int offset = 0; offset < Count; offset++)
        {
            int index = checked(StartIndex + offset);
            string suffix = index.ToString($"D{NumberWidth}");
            identities.Add(new PopulationIdentity(
                index,
                $"{EmailPrefix}{suffix}@{EmailDomain}",
                $"{NickPrefix}{suffix}"));
        }

        return identities;
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            throw new PopulationProvisioningException("Host is required.");
        }

        if (Port is < 1 or > 65535)
        {
            throw new PopulationProvisioningException("Port must be between 1 and 65535.");
        }

        if (Count is < 1 or > 1000)
        {
            throw new PopulationProvisioningException("Count must be between 1 and 1000.");
        }

        if (StartIndex < 1 || NumberWidth is < 1 or > 9)
        {
            throw new PopulationProvisioningException("Start index and number width must be positive and bounded.");
        }

        if (TimeoutSeconds is < 1 or > 300)
        {
            throw new PopulationProvisioningException("Timeout must be between 1 and 300 seconds.");
        }

        if (string.IsNullOrWhiteSpace(EmailPrefix) || string.IsNullOrWhiteSpace(EmailDomain))
        {
            throw new PopulationProvisioningException("Email prefix and domain are required.");
        }

        if (string.IsNullOrWhiteSpace(NickPrefix))
        {
            throw new PopulationProvisioningException("Nick prefix is required.");
        }

        if (string.IsNullOrWhiteSpace(ManifestPath))
        {
            throw new PopulationProvisioningException("Manifest path is required.");
        }

        if (string.IsNullOrWhiteSpace(PasswordEnvironmentVariable))
        {
            throw new PopulationProvisioningException("Password environment-variable name is required.");
        }

        if (PasswordFile != null && string.IsNullOrWhiteSpace(PasswordFile))
        {
            throw new PopulationProvisioningException("Password file path must not be empty.");
        }

        Wizard.Validate();

        foreach (PopulationIdentity identity in BuildIdentitiesWithoutValidation())
        {
            if (identity.Nick.Length is < 3 or > 25 || !identity.Nick.All(c => c <= 127))
            {
                throw new PopulationProvisioningException(
                    $"Generated nick '{identity.Nick}' must contain 3-25 ASCII characters.");
            }

            try
            {
                _ = new MailAddress(identity.Email);
            }
            catch (FormatException)
            {
                throw new PopulationProvisioningException($"Generated email '{identity.Email}' is invalid.");
            }
        }
    }

    private IEnumerable<PopulationIdentity> BuildIdentitiesWithoutValidation()
    {
        for (int offset = 0; offset < Count; offset++)
        {
            int index = checked(StartIndex + offset);
            string suffix = index.ToString($"D{NumberWidth}");
            yield return new PopulationIdentity(
                index,
                $"{EmailPrefix}{suffix}@{EmailDomain}",
                $"{NickPrefix}{suffix}");
        }
    }
}

public sealed class WizardSelection
{
    public int RaceId { get; init; } = 1;
    public int SchoolId { get; init; } = 1;
    public int MajorId { get; init; } = 1;
    public int SparkId { get; init; } = 1;

    public void Validate()
    {
        if (RaceId <= 0 || SchoolId <= 0 || MajorId <= 0 || SparkId <= 0)
        {
            throw new PopulationProvisioningException(
                "Race, school, major, and spark IDs must all be positive. " +
                "The training character path is intentionally forbidden.");
        }
    }
}

public sealed record PopulationIdentity(int Index, string Email, string Nick);

public sealed record ProvisionedCharacter(
    int Index,
    string Email,
    string Nick,
    int CharacterId,
    bool AccountCreated,
    bool CharacterCreated);

public interface IOrdinaryCharacterGateway
{
    Task<ProvisionedCharacter> EnsureCharacterAsync(
        PopulationIdentity identity,
        string password,
        WizardSelection wizard,
        CancellationToken cancellationToken);
}

public interface IPopulationManifestStore
{
    Task<PopulationManifest> LoadAsync(CancellationToken cancellationToken);
    Task SaveAsync(PopulationManifest manifest, CancellationToken cancellationToken);
}

public sealed class PopulationProvisioningRunner
{
    private readonly IOrdinaryCharacterGateway _gateway;
    private readonly IPopulationManifestStore _manifestStore;

    public PopulationProvisioningRunner(
        IOrdinaryCharacterGateway gateway,
        IPopulationManifestStore manifestStore)
    {
        _gateway = gateway;
        _manifestStore = manifestStore;
    }

    public async Task<PopulationManifest> RunAsync(
        PopulationProvisioningOptions options,
        string password,
        Action<ProvisionedCharacter>? onProvisioned,
        CancellationToken cancellationToken)
    {
        options.Validate();
        if (string.IsNullOrEmpty(password))
        {
            throw new PopulationProvisioningException("The population password must not be empty.");
        }

        PopulationManifest manifest = await _manifestStore.LoadAsync(cancellationToken);
        manifest.SchemaVersion = 1;
        manifest.Endpoint = $"{options.Host}:{options.Port}";
        manifest.Wizard = options.Wizard;

        foreach (PopulationIdentity identity in options.BuildIdentities())
        {
            ProvisionedCharacter character = await _gateway.EnsureCharacterAsync(
                identity,
                password,
                options.Wizard,
                cancellationToken);

            manifest.Characters.RemoveAll(c => c.Index == character.Index);
            manifest.Characters.Add(character);
            manifest.Characters.Sort((left, right) => left.Index.CompareTo(right.Index));
            manifest.GeneratedAtUtc = DateTime.UtcNow;
            await _manifestStore.SaveAsync(manifest, cancellationToken);
            onProvisioned?.Invoke(character);
        }

        return manifest;
    }
}

public sealed class PopulationManifest
{
    public int SchemaVersion { get; set; } = 1;
    public DateTime GeneratedAtUtc { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public WizardSelection Wizard { get; set; } = new();
    public List<ProvisionedCharacter> Characters { get; set; } = new();
}

public class PopulationProvisioningException : Exception
{
    public PopulationProvisioningException(string message) : base(message)
    {
    }

    public PopulationProvisioningException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
