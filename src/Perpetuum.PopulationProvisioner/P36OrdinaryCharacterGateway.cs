using System.Net;
using System.Security.Cryptography;
using System.Text;
using Perpetuum.Network;

namespace Perpetuum.PopulationProvisioner;

public sealed class P36OrdinaryCharacterGateway : IOrdinaryCharacterGateway
{
    private readonly string _host;
    private readonly int _port;
    private readonly TimeSpan _timeout;

    public P36OrdinaryCharacterGateway(string host, int port, TimeSpan timeout)
    {
        _host = host;
        _port = port;
        _timeout = timeout;
    }

    public async Task<ProvisionedCharacter> EnsureCharacterAsync(
        PopulationIdentity identity,
        string password,
        WizardSelection wizard,
        CancellationToken cancellationToken)
    {
        wizard.Validate();
        string passwordHash = HashProtocolPassword(password);
        bool accountCreated = false;

        P36ProtocolSession session = await OpenAsync(cancellationToken);
        try
        {
            try
            {
                await session.SignInAsync(identity.Email, passwordHash, cancellationToken);
            }
            catch (P36ProtocolException exception) when (
                exception.ErrorCode == ErrorCodes.AccountHasBeenDisconnected)
            {
                await session.DisposeAsync();
                await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
                session = await OpenAsync(cancellationToken);
                await session.SignInAsync(identity.Email, passwordHash, cancellationToken);
            }
            catch (P36ProtocolException exception) when (exception.ErrorCode == ErrorCodes.NoSuchUser)
            {
                await session.DisposeAsync();
                session = await OpenAsync(cancellationToken);
                await session.CreateAccountAsync(identity.Email, passwordHash, cancellationToken);
                accountCreated = true;

                await session.DisposeAsync();
                session = await OpenAsync(cancellationToken);
                await session.SignInAsync(identity.Email, passwordHash, cancellationToken);
            }

            IReadOnlyList<ExistingCharacter> existingCharacters =
                await session.ListCharactersAsync(cancellationToken);
            ExistingCharacter? expected = existingCharacters.SingleOrDefault(c =>
                string.Equals(c.Nick, identity.Nick, StringComparison.Ordinal));
            if (expected != null)
            {
                return new ProvisionedCharacter(
                    identity.Index,
                    identity.Email,
                    identity.Nick,
                    expected.CharacterId,
                    accountCreated,
                    false);
            }

            if (existingCharacters.Count > 0)
            {
                string found = string.Join(", ", existingCharacters.Select(c => c.Nick));
                throw new PopulationProvisioningException(
                    $"Account '{identity.Email}' already owns unexpected active character(s): {found}. " +
                    "Refusing to mutate or repurpose the account.");
            }

            IDictionary<string, object> wizardData = await session.GetWizardDataAsync(cancellationToken);
            WizardDataValidator.Validate(wizardData, wizard);

            int characterId = await session.CreateCharacterAsync(identity.Nick, wizard, cancellationToken);
            IReadOnlyList<ExistingCharacter> confirmedCharacters =
                await session.ListCharactersAsync(cancellationToken);
            ExistingCharacter? confirmed = confirmedCharacters.SingleOrDefault(c =>
                c.CharacterId == characterId &&
                string.Equals(c.Nick, identity.Nick, StringComparison.Ordinal));
            if (confirmed == null)
            {
                throw new PopulationProvisioningException(
                    $"Server returned character {characterId}, but characterList did not confirm " +
                    $"'{identity.Nick}' on account '{identity.Email}'.");
            }

            return new ProvisionedCharacter(
                identity.Index,
                identity.Email,
                identity.Nick,
                characterId,
                accountCreated,
                true);
        }
        finally
        {
            await session.DisposeAsync();
        }
    }

    public static string HashProtocolPassword(string password)
    {
        byte[] hash = SHA1.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private async Task<P36ProtocolSession> OpenAsync(CancellationToken cancellationToken)
    {
        IPAddress address;
        if (!IPAddress.TryParse(_host, out address!))
        {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(_host, cancellationToken);
            address = addresses.FirstOrDefault(candidate => candidate.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                      ?? throw new PopulationProvisioningException(
                          $"Host '{_host}' did not resolve to an IPv4 address.");
        }

        ClientConnection? connection = null;
        try
        {
            connection = await Task.Run(
                () => ClientConnection.Connect(new IPEndPoint(address, _port)),
                cancellationToken);
            await connection.SendHandshakeAsync().WaitAsync(_timeout, cancellationToken);
        }
        catch (Exception exception) when (exception is not PopulationProvisioningException)
        {
            connection?.Dispose();
            throw new PopulationProvisioningException(
                $"Could not establish a P36.8 relay session with {_host}:{_port}.",
                exception);
        }

        return new P36ProtocolSession(connection, _timeout);
    }
}

public sealed record ExistingCharacter(int CharacterId, string Nick);

public static class WizardDataValidator
{
    public static void Validate(IDictionary<string, object> responseData, WizardSelection selection)
    {
        selection.Validate();
        IDictionary<string, object> result = ProtocolData.RequireDictionary(
            ProtocolData.RequireValue(responseData, k.result),
            k.result);

        IDictionary<string, object> race = FindById(result, "race", selection.RaceId);
        _ = race;
        IDictionary<string, object> school = FindById(result, "school", selection.SchoolId);
        IDictionary<string, object> major = FindById(result, "major", selection.MajorId);
        _ = FindById(result, "spark", selection.SparkId);

        int schoolRace = ProtocolData.RequireInt(school, k.raceID);
        if (schoolRace != selection.RaceId)
        {
            throw new PopulationProvisioningException(
                $"School {selection.SchoolId} belongs to race {schoolRace}, not race {selection.RaceId}.");
        }

        int majorSchool = ProtocolData.RequireInt(major, k.schoolID);
        if (majorSchool != selection.SchoolId)
        {
            throw new PopulationProvisioningException(
                $"Major {selection.MajorId} belongs to school {majorSchool}, not school {selection.SchoolId}.");
        }
    }

    private static IDictionary<string, object> FindById(
        IDictionary<string, object> result,
        string collectionName,
        int expectedId)
    {
        IDictionary<string, object> collection = ProtocolData.RequireDictionary(
            ProtocolData.RequireValue(result, collectionName),
            collectionName);

        foreach (object entryValue in collection.Values)
        {
            IDictionary<string, object> entry = ProtocolData.RequireDictionary(entryValue, collectionName);
            if (ProtocolData.RequireInt(entry, "ID") == expectedId)
            {
                return entry;
            }
        }

        throw new PopulationProvisioningException(
            $"The server's character wizard does not contain {collectionName} ID {expectedId}.");
    }
}

public static class CharacterListParser
{
    public static IReadOnlyList<ExistingCharacter> Parse(IDictionary<string, object> responseData)
    {
        IDictionary<string, object> result = ProtocolData.RequireDictionary(
            ProtocolData.RequireValue(responseData, k.result),
            k.result);
        // GenXY omits an empty nested dictionary. A fresh account therefore
        // legitimately returns result/extensionPoints without a characters
        // field even though CharacterList adds it before serialization.
        if (!result.TryGetValue("characters", out object? charactersValue) || charactersValue == null)
        {
            return Array.Empty<ExistingCharacter>();
        }

        IDictionary<string, object> characters = ProtocolData.RequireDictionary(
            charactersValue,
            "characters");

        List<ExistingCharacter> parsed = new(characters.Count);
        foreach (object characterValue in characters.Values)
        {
            IDictionary<string, object> character = ProtocolData.RequireDictionary(characterValue, "character");
            parsed.Add(new ExistingCharacter(
                ProtocolData.RequireInt(character, k.characterID),
                ProtocolData.RequireString(character, k.nick)));
        }

        return parsed;
    }
}

internal sealed class P36ProtocolSession : IAsyncDisposable
{
    private readonly ClientConnection _connection;
    private readonly TimeSpan _timeout;
    private bool _signedIn;
    private bool _disposed;

    public P36ProtocolSession(ClientConnection connection, TimeSpan timeout)
    {
        _connection = connection;
        _timeout = timeout;
    }

    public async Task CreateAccountAsync(
        string email,
        string passwordHash,
        CancellationToken cancellationToken)
    {
        IMessage message = new MessageBuilder()
            .SetCommand(Commands.AccountOpenCreate)
            .SetData(k.email, email)
            .SetData(k.password, passwordHash)
            .Build();
        await SendAsync(message, cancellationToken);
    }

    public async Task SignInAsync(
        string email,
        string passwordHash,
        CancellationToken cancellationToken)
    {
        string hardwareHash = P36OrdinaryCharacterGateway.HashProtocolPassword(
            email + "|perpetuum-population-provisioner");
        IMessage message = new MessageBuilder()
            .SetCommand(Commands.SignIn)
            .SetData(k.email, email)
            .SetData(k.password, passwordHash)
            .SetData(k.client, 0)
            .SetData(k.hash, hardwareHash)
            .Build();
        await SendAsync(message, cancellationToken);
        _signedIn = true;
    }

    public async Task<IDictionary<string, object>> GetWizardDataAsync(
        CancellationToken cancellationToken)
    {
        IMessage response = await SendAsync(
            new MessageBuilder().SetCommand(Commands.CharacterWizardData).Build(),
            cancellationToken);
        return response.Data;
    }

    public async Task<IReadOnlyList<ExistingCharacter>> ListCharactersAsync(
        CancellationToken cancellationToken)
    {
        IMessage response = await SendAsync(
            new MessageBuilder().SetCommand(Commands.CharacterList).Build(),
            cancellationToken);
        return CharacterListParser.Parse(response.Data);
    }

    public async Task<int> CreateCharacterAsync(
        string nick,
        WizardSelection wizard,
        CancellationToken cancellationToken)
    {
        IMessage request = new MessageBuilder()
            .SetCommand(Commands.CharacterCreate)
            .SetData(k.nick, nick)
            .SetData(k.avatar, new Dictionary<string, object>())
            .SetData(k.raceID, wizard.RaceId)
            .SetData(k.schoolID, wizard.SchoolId)
            .SetData(k.majorID, wizard.MajorId)
            .SetData(k.sparkID, wizard.SparkId)
            .Build();
        IMessage response = await SendAsync(request, cancellationToken);
        return ProtocolData.RequireInt(response.Data, k.characterID);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_signedIn)
        {
            try
            {
                IMessage signOut = new MessageBuilder().SetCommand(Commands.SignOut).Build();
                await SendAsync(signOut, CancellationToken.None);
            }
            catch
            {
                // Disconnect still releases the relay session. Do not hide the
                // provisioning result because a best-effort sign-out failed.
            }
        }

        _connection.Dispose();
    }

    private async Task<IMessage> SendAsync(IMessage request, CancellationToken cancellationToken)
    {
        IMessage response = await _connection.SendAsync(request).WaitAsync(_timeout, cancellationToken);
        if (response.Data.TryGetValue(k.error, out object? errorValue))
        {
            ErrorCodes error = (ErrorCodes)Convert.ToInt32(errorValue);
            if (error != ErrorCodes.NoError)
            {
                throw new P36ProtocolException(request.Command.Text, error);
            }
        }

        return response;
    }
}

public sealed class P36ProtocolException : PopulationProvisioningException
{
    public P36ProtocolException(string command, ErrorCodes errorCode)
        : base($"P36.8 command '{command}' failed with {errorCode} ({(int)errorCode}).")
    {
        Command = command;
        ErrorCode = errorCode;
    }

    public string Command { get; }
    public ErrorCodes ErrorCode { get; }
}

internal static class ProtocolData
{
    public static object RequireValue(IDictionary<string, object> data, string key)
    {
        if (!data.TryGetValue(key, out object? value) || value == null)
        {
            throw new PopulationProvisioningException($"Protocol response omitted '{key}'.");
        }

        return value;
    }

    public static IDictionary<string, object> RequireDictionary(object value, string name)
    {
        return value as IDictionary<string, object>
               ?? throw new PopulationProvisioningException(
                   $"Protocol value '{name}' was not a dictionary.");
    }

    public static int RequireInt(IDictionary<string, object> data, string key)
    {
        object value = RequireValue(data, key);
        try
        {
            return Convert.ToInt32(value);
        }
        catch (Exception exception)
        {
            throw new PopulationProvisioningException(
                $"Protocol value '{key}' was not an integer.",
                exception);
        }
    }

    public static string RequireString(IDictionary<string, object> data, string key)
    {
        return RequireValue(data, key) as string
               ?? throw new PopulationProvisioningException(
                   $"Protocol value '{key}' was not a string.");
    }
}
