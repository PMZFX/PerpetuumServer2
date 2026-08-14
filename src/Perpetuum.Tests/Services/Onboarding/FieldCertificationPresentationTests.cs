using Perpetuum.Services.Onboarding;
using Xunit;

namespace Perpetuum.Tests.Services.Onboarding
{
    public class FieldCertificationPresentationTests
    {
        [Fact]
        public void StartOfShiftBriefingIntroducesUiOnlyAtTheVerifiedTransportAction()
        {
            string briefing = FieldCertificationPresentation.SelectBriefing(true);

            Assert.Contains("Transport training is active in Assignments", briefing);
            Assert.Contains("Robot status and Cargo", briefing);
            Assert.Contains("open Landmarks", briefing);
            Assert.Contains("Deploy", briefing);
            Assert.Contains("Mentor", briefing);
        }

        [Fact]
        public void StartOfShiftNoticeSurfacesTheHiddenClientPanelsInSequence()
        {
            string notice = FieldCertificationPresentation.SelectStartupNotice(true);

            Assert.Contains("Minimize the completed Rookie Checklist", notice);
            Assert.DoesNotContain("Close", notice);
            Assert.Contains("Assignments", notice);
            Assert.Contains("Mentor chat tab", notice);
            Assert.Contains("Deploy", notice);
            Assert.Contains("terrain guidance will follow", notice);
        }

        [Fact]
        public void TerrainNoticeNamesTheClientMenuAndBothRequiredPanels()
        {
            string notice = FieldCertificationPresentation.SelectTerrainWindowsNotice();

            Assert.Contains("upper-right", notice);
            Assert.Contains("Terrain Windows", notice);
            Assert.Contains("Landmarks", notice);
            Assert.Contains("Assignments", notice);
            Assert.Contains("double-click objective A", notice);
        }

        [Fact]
        public void TargetAcquisitionNoticeKeepsTheFirstActionOnTheTeleporter()
        {
            string notice = FieldCertificationPresentation.SelectStartupNotice(false);

            Assert.Contains("Assignments", notice);
            Assert.Contains("Landmarks", notice);
            Assert.Contains("Mentor chat tab", notice);
            Assert.Contains("objective A", notice);
            Assert.Contains("nearby teleporter", notice);
        }

        [Fact]
        public void TargetAcquisitionBriefingTeachesTheOutboundShortcutFirst()
        {
            string briefing = FieldCertificationPresentation.SelectBriefing(false);

            Assert.Contains("nearby teleporter", briefing);
            Assert.Contains("walk", briefing);
            Assert.Contains("faster", briefing);
            Assert.Contains("Shooting Range channel", briefing);
        }
    }
}
