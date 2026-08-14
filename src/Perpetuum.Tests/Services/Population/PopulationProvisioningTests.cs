using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Perpetuum.PopulationProvisioner;
using Xunit;

namespace Perpetuum.Tests.Services.Population;

public class PopulationProvisioningTests
{
    [Fact]
    public void OptionsBuildDeterministicOneCharacterPerAccountIdentities()
    {
        PopulationProvisioningOptions options = new()
        {
            Count = 3,
            StartIndex = 7,
            NumberWidth = 3,
            EmailPrefix = "lab-",
            EmailDomain = "example.invalid",
            NickPrefix = "Worker"
        };

        IReadOnlyList<PopulationIdentity> identities = options.BuildIdentities();

        Assert.Equal(new[] { 7, 8, 9 }, identities.Select(i => i.Index));
        Assert.Equal(
            new[] { "lab-007@example.invalid", "lab-008@example.invalid", "lab-009@example.invalid" },
            identities.Select(i => i.Email));
        Assert.Equal(new[] { "Worker007", "Worker008", "Worker009" }, identities.Select(i => i.Nick));
        Assert.Equal(3, identities.Select(i => i.Email).Distinct().Count());
    }

    [Theory]
    [InlineData(0, 1, 1, 1)]
    [InlineData(1, 0, 1, 1)]
    [InlineData(1, 1, 0, 1)]
    [InlineData(1, 1, 1, 0)]
    public void WizardSelectionRejectsTrainingOrImplicitIds(
        int raceId,
        int schoolId,
        int majorId,
        int sparkId)
    {
        WizardSelection selection = new()
        {
            RaceId = raceId,
            SchoolId = schoolId,
            MajorId = majorId,
            SparkId = sparkId
        };

        PopulationProvisioningException exception = Assert.Throws<PopulationProvisioningException>(
            selection.Validate);

        Assert.Contains("training character path is intentionally forbidden", exception.Message);
    }

    [Fact]
    public void WizardDataRequiresAuthoritativeRelationships()
    {
        IDictionary<string, object> response = WizardResponse(
            raceId: 2,
            schoolId: 4,
            schoolRaceId: 2,
            majorId: 10,
            majorSchoolId: 4,
            sparkId: 3);
        WizardSelection selection = new()
        {
            RaceId = 2,
            SchoolId = 4,
            MajorId = 10,
            SparkId = 3
        };

        WizardDataValidator.Validate(response, selection);

        IDictionary<string, object> wrongSchool = WizardResponse(2, 4, 1, 10, 4, 3);
        Assert.Throws<PopulationProvisioningException>(
            () => WizardDataValidator.Validate(wrongSchool, selection));

        IDictionary<string, object> wrongMajor = WizardResponse(2, 4, 2, 10, 7, 3);
        Assert.Throws<PopulationProvisioningException>(
            () => WizardDataValidator.Validate(wrongMajor, selection));
    }

    [Fact]
    public void CharacterListParserReadsOnlyAccountCharacterIdentity()
    {
        Dictionary<string, object> response = new()
        {
            [k.result] = new Dictionary<string, object>
            {
                ["characters"] = new Dictionary<string, object>
                {
                    ["c0"] = new Dictionary<string, object>
                    {
                        [k.characterID] = 41,
                        [k.nick] = "Miner0041",
                        [k.credit] = 20000L
                    }
                },
                ["extensionPoints"] = 0
            }
        };

        ExistingCharacter character = Assert.Single(CharacterListParser.Parse(response));

        Assert.Equal(41, character.CharacterId);
        Assert.Equal("Miner0041", character.Nick);
    }

    [Fact]
    public void CharacterListParserTreatsGenxyOmittedEmptyDictionaryAsNoCharacters()
    {
        Dictionary<string, object> response = new()
        {
            [k.result] = new Dictionary<string, object>
            {
                ["extensionPoints"] = 0
            }
        };

        Assert.Empty(CharacterListParser.Parse(response));
    }

    [Fact]
    public async Task RunnerPersistsEveryConfirmedCharacterForSafeResume()
    {
        PopulationProvisioningOptions options = new()
        {
            Count = 3,
            EmailPrefix = "resume-",
            NickPrefix = "Resume"
        };
        FakeGateway gateway = new();
        MemoryManifestStore store = new();
        PopulationProvisioningRunner runner = new(gateway, store);

        PopulationManifest manifest = await runner.RunAsync(
            options,
            "not-written",
            null,
            CancellationToken.None);

        Assert.Equal(3, manifest.Characters.Count);
        Assert.Equal(3, store.SaveCount);
        Assert.Equal(new[] { 1001, 1002, 1003 }, manifest.Characters.Select(c => c.CharacterId));
    }

    [Fact]
    public async Task RunnerLeavesConfirmedManifestWhenLaterIdentityFails()
    {
        PopulationProvisioningOptions options = new()
        {
            Count = 3,
            EmailPrefix = "partial-",
            NickPrefix = "Partial"
        };
        FakeGateway gateway = new(failIndex: 2);
        MemoryManifestStore store = new();
        PopulationProvisioningRunner runner = new(gateway, store);

        await Assert.ThrowsAsync<PopulationProvisioningException>(() => runner.RunAsync(
            options,
            "not-written",
            null,
            CancellationToken.None));

        ProvisionedCharacter confirmed = Assert.Single(store.Manifest.Characters);
        Assert.Equal(1, confirmed.Index);
        Assert.Equal(1, store.SaveCount);
    }

    [Fact]
    public void ManifestAndOptionsCannotSerializePasswordOrProtocolHash()
    {
        PopulationManifest manifest = new()
        {
            Endpoint = "127.0.0.1:17800",
            Characters =
            {
                new ProvisionedCharacter(1, "bot@example.invalid", "Bot0001", 77, true, true)
            }
        };

        string json = JsonSerializer.Serialize(manifest);

        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("5baa61e4c9b93f3f0682250b6cf8331b7ee68fd8",
            P36OrdinaryCharacterGateway.HashProtocolPassword("password"));
    }

    [Fact]
    public void CommandLineSupportsDryRunButNoPasswordArgument()
    {
        CommandLineOptions parsed = CommandLineOptions.Parse(new[]
        {
            "--count", "4",
            "--start-index", "10",
            "--school-id", "2",
            "--dry-run"
        });

        Assert.True(parsed.Provisioning.DryRun);
        Assert.Equal(4, parsed.Provisioning.Count);
        Assert.Equal(10, parsed.Provisioning.StartIndex);
        Assert.Equal(2, parsed.Provisioning.Wizard.SchoolId);
        Assert.Throws<PopulationProvisioningException>(
            () => CommandLineOptions.Parse(new[] { "--password", "secret" }));
    }

    private static IDictionary<string, object> WizardResponse(
        int raceId,
        int schoolId,
        int schoolRaceId,
        int majorId,
        int majorSchoolId,
        int sparkId)
    {
        static Dictionary<string, object> Collection(Dictionary<string, object> entry)
        {
            return new Dictionary<string, object> { ["w0"] = entry };
        }

        return new Dictionary<string, object>
        {
            [k.result] = new Dictionary<string, object>
            {
                ["race"] = Collection(new Dictionary<string, object> { ["ID"] = raceId }),
                ["school"] = Collection(new Dictionary<string, object>
                {
                    ["ID"] = schoolId,
                    [k.raceID] = schoolRaceId
                }),
                ["major"] = Collection(new Dictionary<string, object>
                {
                    ["ID"] = majorId,
                    [k.schoolID] = majorSchoolId
                }),
                ["spark"] = Collection(new Dictionary<string, object> { ["ID"] = sparkId })
            }
        };
    }

    private sealed class FakeGateway : IOrdinaryCharacterGateway
    {
        private readonly int? _failIndex;

        public FakeGateway(int? failIndex = null)
        {
            _failIndex = failIndex;
        }

        public Task<ProvisionedCharacter> EnsureCharacterAsync(
            PopulationIdentity identity,
            string password,
            WizardSelection wizard,
            CancellationToken cancellationToken)
        {
            if (_failIndex == identity.Index)
            {
                throw new PopulationProvisioningException("expected failure");
            }

            return Task.FromResult(new ProvisionedCharacter(
                identity.Index,
                identity.Email,
                identity.Nick,
                1000 + identity.Index,
                true,
                true));
        }
    }

    private sealed class MemoryManifestStore : IPopulationManifestStore
    {
        public PopulationManifest Manifest { get; private set; } = new();
        public int SaveCount { get; private set; }

        public Task<PopulationManifest> LoadAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(Manifest);
        }

        public Task SaveAsync(PopulationManifest manifest, CancellationToken cancellationToken)
        {
            Manifest = manifest;
            SaveCount++;
            return Task.CompletedTask;
        }
    }
}
