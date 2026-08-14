SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
GO

BEGIN TRANSACTION;

DECLARE @TransportMissionId INT =
(
    SELECT id
    FROM dbo.missions
    WHERE name = 'mission_tutorialchecklist_transport'
      AND title = 'mission_tutorialchecklist_transport_title'
      AND locationid = 34
);

IF @TransportMissionId IS NULL
    THROW 50000, 'Required Server2 Transport Training mission was not found.', 1;

IF
(
    SELECT COUNT(*)
    FROM dbo.missiontargets
    WHERE missionid = @TransportMissionId
) <> 3
    THROW 50000, 'Transport Training does not contain exactly three objectives.', 1;

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.missiontargets
    WHERE missionid = @TransportMissionId
      AND name = 'mission_tutorialchecklist_transport_target0'
      AND targettype = 3
      AND targetorder = 0
      AND displayorder = 0
      AND targetpositionzone = 45
      AND targetpositionx = 416
      AND targetpositiony = 591
)
    THROW 50000, 'Transport Training reach-position objective changed unexpectedly.', 1;

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.missiontargets
    WHERE missionid = @TransportMissionId
      AND name = 'mission_tutorialchecklist_transport_target1'
      AND targettype = 13
      AND targetorder = 1
      AND displayorder = 1
      AND structureeid = 2518
)
    THROW 50000, 'Transport Training Item Supply objective changed unexpectedly.', 1;

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.missiontargets
    WHERE missionid = @TransportMissionId
      AND name = 'mission_tutorialchecklist_transport_target2'
      AND targettype = 9
      AND targetorder = 2
      AND displayorder = 2
      AND structureeid = 2519
)
    THROW 50000, 'Transport Training Submit Item objective changed unexpectedly.', 1;

UPDATE dbo.missiontargets
SET description = CASE name
    WHEN 'mission_tutorialchecklist_transport_target0'
        THEN 'mission_sfc_transport_reach'
    WHEN 'mission_tutorialchecklist_transport_target1'
        THEN 'mission_sfc_transport_supply'
    WHEN 'mission_tutorialchecklist_transport_target2'
        THEN 'mission_sfc_transport_submit'
END
WHERE missionid = @TransportMissionId
  AND name IN
  (
      'mission_tutorialchecklist_transport_target0',
      'mission_tutorialchecklist_transport_target1',
      'mission_tutorialchecklist_transport_target2'
  );

IF EXISTS
(
    SELECT 1
    FROM dbo.missiontargets
    WHERE missionid = @TransportMissionId
      AND
      (
          (name = 'mission_tutorialchecklist_transport_target0' AND description <> 'mission_sfc_transport_reach')
          OR
          (name = 'mission_tutorialchecklist_transport_target1' AND description <> 'mission_sfc_transport_supply')
          OR
          (name = 'mission_tutorialchecklist_transport_target2' AND description <> 'mission_sfc_transport_submit')
      )
)
    THROW 50000, 'Transport Training interaction guidance was not applied consistently.', 1;

COMMIT TRANSACTION;
GO
