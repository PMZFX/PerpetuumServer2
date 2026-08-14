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
);

DECLARE @TrainingLocationId INT =
(
    SELECT id
    FROM dbo.missionlocations
    WHERE zoneid = 45
      AND locationeid = 2432
      AND x BETWEEN 448 AND 449
      AND y BETWEEN 601 AND 602
);

IF @TransportMissionId IS NULL
    THROW 50000, 'Required Server2 Transport Training mission was not found.', 1;

IF @TrainingLocationId IS NULL
    THROW 50000, 'Required Server2 virtual training hub mission location was not found.', 1;

DECLARE @ShootingRangePresenceId INT =
(
    SELECT id
    FROM dbo.npcpresence
    WHERE name = 'training_shooting_range_presence'
      AND spawnid = 48
      AND enabled = 1
);

IF @ShootingRangePresenceId IS NULL
    THROW 50000, 'Required Server2 shooting-range presence was not found.', 1;

IF
(
    SELECT COUNT(*)
    FROM dbo.npcflock
    WHERE presenceid = @ShootingRangePresenceId
      AND enabled = 1
) <> 2
    THROW 50000, 'Server2 shooting-range presence has an unexpected enabled flock count.', 1;

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.npcflock
    WHERE presenceid = @ShootingRangePresenceId
      AND enabled = 1
      AND definition = 1473
      AND spawnoriginX = 676
      AND spawnoriginY = 414
      AND homerange = 30
)
    THROW 50000, 'Required Server2 dummy-decoy training flock was not found.', 1;

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.npcflock
    WHERE presenceid = @ShootingRangePresenceId
      AND enabled = 1
      AND definition = 5334
      AND spawnoriginX = 713
      AND spawnoriginY = 406
      AND homerange = 2
)
    THROW 50000, 'Required Server2 training-Scarab flock was not found.', 1;

IF EXISTS
(
    SELECT 1
    FROM dbo.npcflock
    WHERE presenceid = @ShootingRangePresenceId
      AND enabled = 1
      AND definition NOT IN (1473, 5334)
)
    THROW 50000, 'Server2 shooting-range presence contains an unapproved target definition.', 1;

DECLARE @DummyFlockId INT =
(
    SELECT id
    FROM dbo.npcflock
    WHERE presenceid = @ShootingRangePresenceId
      AND enabled = 1
      AND definition = 1473
      AND spawnoriginX = 676
      AND spawnoriginY = 414
      AND homerange = 30
);

DECLARE @ScarabFlockId INT =
(
    SELECT id
    FROM dbo.npcflock
    WHERE presenceid = @ShootingRangePresenceId
      AND enabled = 1
      AND definition = 5334
      AND spawnoriginX = 713
      AND spawnoriginY = 406
      AND homerange = 2
);

IF @DummyFlockId IS NULL OR @ScarabFlockId IS NULL
    THROW 50000, 'Server2 shooting-range flock IDs could not be resolved safely.', 1;

DECLARE @TrainingAmmoDefinition INT = 259;

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.entitydefaults
    WHERE definition = @TrainingAmmoDefinition
      AND definitionname = 'def_ammo_small_projectile_a'
      AND enabled = 1
)
    THROW 50000, 'Required Server2 training ammunition definition was not found.', 1;

IF EXISTS
(
    SELECT flockid
    FROM dbo.npcflockloot
    WHERE flockid IN (@DummyFlockId, @ScarabFlockId)
      AND lootdefinition = @TrainingAmmoDefinition
    GROUP BY flockid
    HAVING COUNT(*) > 1
)
    THROW 50000, 'Server2 shooting-range ammunition loot contains duplicate rows.', 1;

IF EXISTS
(
    SELECT 1
    FROM dbo.npcflockloot
    WHERE flockid = @DummyFlockId
      AND lootdefinition = @TrainingAmmoDefinition
)
BEGIN
    UPDATE dbo.npcflockloot
    SET minquantity = 5,
        quantity = 5,
        probability = 1,
        repackaged = 0,
        dontdamage = 1
    WHERE flockid = @DummyFlockId
      AND lootdefinition = @TrainingAmmoDefinition;
END;
ELSE
BEGIN
    INSERT dbo.npcflockloot
    (
        flockid, lootdefinition, minquantity, quantity,
        probability, repackaged, dontdamage
    )
    VALUES
    (
        @DummyFlockId, @TrainingAmmoDefinition, 5, 5,
        1, 0, 1
    );
END;

IF EXISTS
(
    SELECT 1
    FROM dbo.npcflockloot
    WHERE flockid = @ScarabFlockId
      AND lootdefinition = @TrainingAmmoDefinition
)
BEGIN
    UPDATE dbo.npcflockloot
    SET minquantity = 5,
        quantity = 5,
        probability = 1,
        repackaged = 0,
        dontdamage = 1
    WHERE flockid = @ScarabFlockId
      AND lootdefinition = @TrainingAmmoDefinition;
END;
ELSE
BEGIN
    INSERT dbo.npcflockloot
    (
        flockid, lootdefinition, minquantity, quantity,
        probability, repackaged, dontdamage
    )
    VALUES
    (
        @ScarabFlockId, @TrainingAmmoDefinition, 5, 5,
        1, 0, 1
    );
END;

IF
(
    SELECT COUNT(*)
    FROM dbo.npcflockloot
    WHERE flockid IN (@DummyFlockId, @ScarabFlockId)
      AND lootdefinition = @TrainingAmmoDefinition
      AND minquantity = 5
      AND quantity = 5
      AND probability = 1
      AND repackaged = 0
      AND dontdamage = 1
) <> 2
    THROW 50000, 'Server2 shooting-range ammunition loot contract is inconsistent.', 1;

DECLARE @OutboundTeleportChannel INT =
(
    SELECT td.id
    FROM dbo.teleportdescriptions td
    INNER JOIN dbo.zoneentities sourceColumn ON sourceColumn.eid = td.sourcecolumn
    INNER JOIN dbo.zoneentities targetColumn ON targetColumn.eid = td.targetcolumn
    WHERE td.description = 'training_tp_triangle_a_to_training_tp_triangle_b'
      AND td.sourcezone = 45
      AND td.targetzone = 45
      AND td.active = 1
      AND td.listable = 1
      AND td.type = 1
      AND sourceColumn.zoneID = 45
      AND sourceColumn.ename = 'training_tp_triangle_a'
      AND sourceColumn.x BETWEEN 496 AND 497
      AND sourceColumn.y BETWEEN 570 AND 571
      AND targetColumn.zoneID = 45
      AND targetColumn.ename = 'training_tp_triangle_b'
      AND targetColumn.x BETWEEN 676 AND 677
      AND targetColumn.y BETWEEN 413 AND 414
);

IF @OutboundTeleportChannel IS NULL OR @OutboundTeleportChannel <> 328
    THROW 50000, 'Required Server2 shooting-range outbound teleport channel was not found.', 1;

DECLARE @CombatMissionId INT =
(
    SELECT id
    FROM dbo.missions
    WHERE name = 'mission_syndicate_field_certification_combat'
);

IF @CombatMissionId IS NULL
BEGIN
    INSERT dbo.missions
    (
        name,
        title,
        description,
        missiontype,
        issuerid,
        isunique,
        missionpack,
        missionlevel,
        durationminutes,
        successmessage,
        failmessage,
        listable,
        alwaysenabled,
        rewardfee,
        locationid,
        behaviourtype,
        sourceagent
    )
    VALUES
    (
        'mission_syndicate_field_certification_combat',
        'mission_sfc_target_acquisition_title',
        'mission_sfc_target_acquisition_description',
        15,
        197,
        1,
        0,
        0,
        360,
        'mission_sfc_target_acquisition_success',
        NULL,
        1,
        0,
        15000,
        @TrainingLocationId,
        1,
        NULL
    );

    SET @CombatMissionId = CONVERT(INT, SCOPE_IDENTITY());
END;
ELSE
BEGIN
    UPDATE dbo.missions
    SET title = 'mission_sfc_target_acquisition_title',
        description = 'mission_sfc_target_acquisition_description',
        missiontype = 15,
        issuerid = 197,
        isunique = 1,
        missionlevel = 0,
        durationminutes = 360,
        successmessage = 'mission_sfc_target_acquisition_success',
        listable = 1,
        alwaysenabled = 0,
        rewardfee = 15000,
        locationid = @TrainingLocationId,
        behaviourtype = 1
    WHERE id = @CombatMissionId;
END;

IF EXISTS
(
    SELECT 1
    FROM dbo.missions
    WHERE id = @TransportMissionId
      AND missionidonsuccess IS NOT NULL
      AND missionidonsuccess <> @CombatMissionId
)
    THROW 50000, 'Transport Training already has a different successor mission.', 1;

UPDATE dbo.missions
SET missionidonsuccess = @CombatMissionId
WHERE id = @TransportMissionId;

DECLARE @ReachTeleporterTargetId INT =
(
    SELECT id FROM dbo.missiontargets
    WHERE missionid = @CombatMissionId
      AND name = 'mission_sfc_target_acquisition_reach'
);

IF @ReachTeleporterTargetId IS NULL
BEGIN
    INSERT dbo.missiontargets
    (
        name, description, missionid, targettype, quantity,
        targetpositionx, targetpositiony, targetpositionrange, targetpositionzone,
        checkposition, targetorder, displayorder, optional, hidden,
        spawnnpcs, snaptonextstructure, usequantityonly
    )
    VALUES
    (
        'mission_sfc_target_acquisition_reach',
        'mission_sfc_target_acquisition_reach',
        @CombatMissionId, 3, NULL,
        496, 570, 12, 45,
        1, 0, 0, 0, 0,
        0, 0, 0
    );
END;
ELSE
BEGIN
    UPDATE dbo.missiontargets
    SET description = 'mission_sfc_target_acquisition_reach',
        targettype = 3,
        definition = NULL,
        quantity = NULL,
        targetpositionx = 496,
        targetpositiony = 570,
        targetpositionrange = 12,
        targetpositionzone = 45,
        checkposition = 1,
        teleportchannel = NULL,
        npcpresenceid = NULL,
        targetorder = 0,
        displayorder = 0,
        optional = 0,
        hidden = 0,
        usequantityonly = 0
    WHERE id = @ReachTeleporterTargetId;
END;

DECLARE @TeleportTargetId INT =
(
    SELECT id FROM dbo.missiontargets
    WHERE missionid = @CombatMissionId
      AND name = 'mission_sfc_target_acquisition_teleport'
);

IF @TeleportTargetId IS NULL
BEGIN
    INSERT dbo.missiontargets
    (
        name, description, missionid, targettype, teleportchannel,
        targetorder, displayorder, optional, hidden,
        spawnnpcs, snaptonextstructure, usequantityonly
    )
    VALUES
    (
        'mission_sfc_target_acquisition_teleport',
        'mission_sfc_target_acquisition_teleport',
        @CombatMissionId, 17, @OutboundTeleportChannel,
        1, 1, 0, 0,
        0, 0, 0
    );
END;
ELSE
BEGIN
    UPDATE dbo.missiontargets
    SET description = 'mission_sfc_target_acquisition_teleport',
        targettype = 17,
        definition = NULL,
        quantity = NULL,
        targetpositionx = NULL,
        targetpositiony = NULL,
        targetpositionrange = NULL,
        targetpositionzone = NULL,
        checkposition = 0,
        teleportchannel = @OutboundTeleportChannel,
        npcpresenceid = NULL,
        targetorder = 1,
        displayorder = 1,
        optional = 0,
        hidden = 0,
        usequantityonly = 0
    WHERE id = @TeleportTargetId;
END;

DECLARE @ArriveTargetId INT =
(
    SELECT id FROM dbo.missiontargets
    WHERE missionid = @CombatMissionId
      AND name = 'mission_sfc_target_acquisition_arrive'
);

IF @ArriveTargetId IS NULL
BEGIN
    INSERT dbo.missiontargets
    (
        name, description, missionid, targettype, quantity,
        targetpositionx, targetpositiony, targetpositionrange, targetpositionzone,
        checkposition, targetorder, displayorder, optional, hidden,
        spawnnpcs, snaptonextstructure, usequantityonly
    )
    VALUES
    (
        'mission_sfc_target_acquisition_arrive',
        'mission_sfc_target_acquisition_arrive',
        @CombatMissionId, 3, NULL,
        676, 414, 15, 45,
        1, 2, 2, 0, 0,
        0, 0, 0
    );
END;
ELSE
BEGIN
    UPDATE dbo.missiontargets
    SET description = 'mission_sfc_target_acquisition_arrive',
        targettype = 3,
        definition = NULL,
        quantity = NULL,
        targetpositionx = 676,
        targetpositiony = 414,
        targetpositionrange = 15,
        targetpositionzone = 45,
        checkposition = 1,
        teleportchannel = NULL,
        npcpresenceid = NULL,
        targetorder = 2,
        displayorder = 2,
        optional = 0,
        hidden = 0,
        usequantityonly = 0
    WHERE id = @ArriveTargetId;
END;

DECLARE @LockTargetId INT =
(
    SELECT id FROM dbo.missiontargets
    WHERE missionid = @CombatMissionId
      AND name = 'mission_sfc_target_acquisition_lock'
);

IF @LockTargetId IS NULL
BEGIN
    INSERT dbo.missiontargets
    (
        name, description, missionid, targettype, definition, quantity,
        targetpositionx, targetpositiony, targetpositionrange, targetpositionzone,
        checkposition, npcpresenceid, targetorder, displayorder, optional, hidden,
        spawnnpcs, snaptonextstructure, usequantityonly
    )
    VALUES
    (
        'mission_sfc_target_acquisition_lock',
        'mission_sfc_target_acquisition_lock',
        @CombatMissionId, 23, 1473, 1,
        676, 414, 75, 45,
        1, @ShootingRangePresenceId, 3, 3, 0, 0,
        0, 0, 0
    );
END;
ELSE
BEGIN
    UPDATE dbo.missiontargets
    SET description = 'mission_sfc_target_acquisition_lock',
        targettype = 23,
        definition = 1473,
        quantity = 1,
        targetpositionx = 676,
        targetpositiony = 414,
        targetpositionrange = 75,
        targetpositionzone = 45,
        checkposition = 1,
        teleportchannel = NULL,
        npcpresenceid = @ShootingRangePresenceId,
        targetorder = 3,
        displayorder = 3,
        optional = 0,
        hidden = 0,
        usequantityonly = 0
    WHERE id = @LockTargetId;
END;

DECLARE @DestroyTargetId INT =
(
    SELECT id FROM dbo.missiontargets
    WHERE missionid = @CombatMissionId
      AND name = 'mission_sfc_target_acquisition_destroy'
);

IF @DestroyTargetId IS NULL
BEGIN
    INSERT dbo.missiontargets
    (
        name, description, missionid, targettype, definition, quantity,
        targetpositionx, targetpositiony, targetpositionrange, targetpositionzone,
        checkposition, npcpresenceid, targetorder, displayorder, optional, hidden,
        spawnnpcs, snaptonextstructure, usequantityonly
    )
    VALUES
    (
        'mission_sfc_target_acquisition_destroy',
        'mission_sfc_target_acquisition_destroy',
        @CombatMissionId, 4, 1473, 1,
        676, 414, 75, 45,
        1, @ShootingRangePresenceId, 4, 4, 0, 0,
        0, 0, 0
    );
END;
ELSE
BEGIN
    UPDATE dbo.missiontargets
    SET description = 'mission_sfc_target_acquisition_destroy',
        targettype = 4,
        definition = 1473,
        quantity = 1,
        targetpositionx = 676,
        targetpositiony = 414,
        targetpositionrange = 75,
        targetpositionzone = 45,
        checkposition = 1,
        teleportchannel = NULL,
        npcpresenceid = @ShootingRangePresenceId,
        targetorder = 4,
        displayorder = 4,
        optional = 0,
        hidden = 0,
        usequantityonly = 0
    WHERE id = @DestroyTargetId;
END;

DECLARE @LootTargetId INT =
(
    SELECT id FROM dbo.missiontargets
    WHERE missionid = @CombatMissionId
      AND name = 'mission_sfc_target_acquisition_loot'
);

IF @LootTargetId IS NULL
BEGIN
    INSERT dbo.missiontargets
    (
        name, description, missionid, targettype, definition, quantity,
        targetpositionx, targetpositiony, targetpositionrange, targetpositionzone,
        checkposition, targetorder, displayorder, optional, hidden,
        spawnnpcs, snaptonextstructure, usequantityonly
    )
    VALUES
    (
        'mission_sfc_target_acquisition_loot',
        'mission_sfc_target_acquisition_loot',
        @CombatMissionId, 2, @TrainingAmmoDefinition, 1,
        676, 414, 75, 45,
        1, 5, 5, 0, 0,
        0, 0, 0
    );
END;
ELSE
BEGIN
    UPDATE dbo.missiontargets
    SET description = 'mission_sfc_target_acquisition_loot',
        targettype = 2,
        definition = @TrainingAmmoDefinition,
        quantity = 1,
        targetpositionx = 676,
        targetpositiony = 414,
        targetpositionrange = 75,
        targetpositionzone = 45,
        checkposition = 1,
        teleportchannel = NULL,
        npcpresenceid = NULL,
        targetorder = 5,
        displayorder = 5,
        optional = 0,
        hidden = 0,
        usequantityonly = 0
    WHERE id = @LootTargetId;
END;

DECLARE @ReturnTargetId INT =
(
    SELECT id FROM dbo.missiontargets
    WHERE missionid = @CombatMissionId
      AND name = 'mission_sfc_target_acquisition_return'
);

IF @ReturnTargetId IS NULL
BEGIN
    INSERT dbo.missiontargets
    (
        name, description, missionid, targettype, quantity,
        targetpositionx, targetpositiony, targetpositionrange, targetpositionzone,
        checkposition, targetorder, displayorder, optional, hidden,
        spawnnpcs, snaptonextstructure, usequantityonly
    )
    VALUES
    (
        'mission_sfc_target_acquisition_return',
        'mission_sfc_target_acquisition_return',
        @CombatMissionId, 3, NULL,
        448, 602, 30, 45,
        1, 6, 6, 0, 0,
        0, 0, 0
    );
END;
ELSE
BEGIN
    UPDATE dbo.missiontargets
    SET description = 'mission_sfc_target_acquisition_return',
        targettype = 3,
        definition = NULL,
        quantity = NULL,
        targetpositionx = 448,
        targetpositiony = 602,
        targetpositionrange = 30,
        targetpositionzone = 45,
        checkposition = 1,
        teleportchannel = NULL,
        npcpresenceid = NULL,
        targetorder = 6,
        displayorder = 6,
        optional = 0,
        hidden = 0,
        usequantityonly = 0
    WHERE id = @ReturnTargetId;
END;

IF EXISTS
(
    SELECT 1
    FROM dbo.missiontargets
    WHERE missionid = @CombatMissionId
      AND name NOT IN
      (
          'mission_sfc_target_acquisition_reach',
          'mission_sfc_target_acquisition_teleport',
          'mission_sfc_target_acquisition_arrive',
          'mission_sfc_target_acquisition_lock',
          'mission_sfc_target_acquisition_destroy',
          'mission_sfc_target_acquisition_loot',
          'mission_sfc_target_acquisition_return'
      )
)
    THROW 50000, 'Combat certification contains an unexpected objective.', 1;

IF
(
    SELECT COUNT(*)
    FROM dbo.missiontargets
    WHERE missionid = @CombatMissionId
) <> 7
    THROW 50000, 'Combat certification does not contain exactly seven objectives.', 1;

IF EXISTS
(
    SELECT 1
    FROM dbo.missiontargets
    WHERE missionid = @CombatMissionId
      AND name IN
      (
          'mission_sfc_target_acquisition_lock',
          'mission_sfc_target_acquisition_destroy'
      )
      AND
      (
          definition <> 1473
          OR npcpresenceid <> @ShootingRangePresenceId
          OR targetpositionzone <> 45
          OR targetpositionx <> 676
          OR targetpositiony <> 414
          OR targetpositionrange <> 75
          OR checkposition <> 1
      )
)
    THROW 50000, 'Combat certification shooting-range target contract is inconsistent.', 1;

IF NOT EXISTS
(
    SELECT 1
    FROM dbo.missiontargets
    WHERE missionid = @CombatMissionId
      AND name = 'mission_sfc_target_acquisition_loot'
      AND targettype = 2
      AND definition = @TrainingAmmoDefinition
      AND quantity = 1
      AND targetpositionzone = 45
      AND targetpositionx = 676
      AND targetpositiony = 414
      AND targetpositionrange = 75
      AND checkposition = 1
      AND targetorder = 5
      AND displayorder = 5
)
    THROW 50000, 'Combat certification loot target contract is inconsistent.', 1;

COMMIT TRANSACTION;
GO
