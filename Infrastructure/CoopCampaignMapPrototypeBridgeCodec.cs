using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CoopSpectator.Infrastructure
{
    public static class CoopCampaignMapPrototypeBridgeCodec
    {
        private static string EncodePartyPoses(CoopCampaignMapPrototypeHostSnapshot snapshot)
        {
            if (!CoopCampaignMapPartyPoseBatchCodec.IsBound(snapshot.PartyPoses, snapshot.SessionId,
                    snapshot.Revision, snapshot.CatalogRevision, snapshot.Conversation?.IsActive == true) ||
                !CoopCampaignMapPartyPoseBatchCodec.TryEncode(snapshot.PartyPoses, out var encoded))
                throw new ArgumentException("Invalid party poses.");
            return encoded;
        }
        private static string EncodeMapBar(CoopCampaignMapPrototypeHostSnapshot snapshot)
        {
            if (!CoopCampaignMapBarCodec.TryEncode(snapshot.Revision, snapshot.MapBar, out var bytes))
                throw new ArgumentException("Invalid map bar presentation.");
            return Convert.ToBase64String(bytes);
        }

        private static bool TryReadMapBar(Dictionary<string, string> values, int revision,
            out CoopCampaignMapBarPresentation bar)
        {
            bar = null;
            if (!values.TryGetValue("MapBarPresentation", out var encoded) ||
                encoded.Length > ((CoopCampaignMapBarCodec.MaximumBytes + 2) / 3) * 4) return false;
            try
            {
                var bytes = Convert.FromBase64String(encoded);
                return Convert.ToBase64String(bytes) == encoded && CoopCampaignMapBarCodec.TryDecode(bytes, revision, out bar);
            }
            catch (FormatException) { return false; }
        }
        private static string EncodeBattleMarkers(CoopCampaignMapPrototypeHostSnapshot snapshot)
        {
            if (!CoopCampaignMapBattleMarkerCodec.TryEncode(snapshot.Revision, snapshot.BattleMarkers, out var bytes))
                throw new ArgumentException("Invalid battle markers.");
            return Convert.ToBase64String(bytes);
        }

        private static bool TryReadBattleMarkers(Dictionary<string, string> values, int revision,
            out CoopCampaignMapBattleMarker[] markers)
        {
            markers = null;
            if (!values.TryGetValue("BattleMarkers", out var encoded) ||
                encoded.Length > ((CoopCampaignMapBattleMarkerCodec.MaximumBytes + 2) / 3) * 4) return false;
            try
            {
                var bytes = Convert.FromBase64String(encoded);
                return Convert.ToBase64String(bytes) == encoded &&
                    CoopCampaignMapBattleMarkerCodec.TryDecode(bytes, revision, out markers);
            }
            catch (FormatException) { return false; }
        }

        private static string EncodeMenu(CoopCampaignMapPrototypeHostSnapshot snapshot)
        {
            if (!CoopCampaignMapMenuCodec.TrySerialize(snapshot.Revision, snapshot.Menu, out var bytes))
                throw new ArgumentException("Invalid menu presentation.");
            return Convert.ToBase64String(bytes);
        }

        private static bool TryReadMenu(Dictionary<string, string> values, int expectedRevision,
            out CoopCampaignMapMenuPresentation menu)
        {
            menu = null;
            if (!values.TryGetValue("MenuPresentation", out var encoded) ||
                encoded.Length > ((CoopCampaignMapMenuCodec.MaxPayloadBytes + 2) / 3) * 4) return false;
            try
            {
                if (!CoopCampaignMapMenuCodec.TryDeserialize(Convert.FromBase64String(encoded),
                    out var revision, out var decoded) || revision != expectedRevision) return false;
                menu = decoded; return true;
            }
            catch (FormatException) { return false; }
        }
        private static string EncodeHud(CoopCampaignMapConversationHud hud)
        {
            if (!CoopConversationHudCodec.TrySerialize(hud, out var bytes))
                throw new ArgumentException("Invalid conversation HUD.");
            return Convert.ToBase64String(bytes);
        }

        private static bool TryReadHud(Dictionary<string, string> values, out CoopCampaignMapConversationHud hud)
        {
            hud = null;
            if (!values.TryGetValue("ConversationHud", out var encoded) ||
                encoded.Length > ((CoopConversationHudCodec.MaxPayloadBytes + 2) / 3) * 4) return false;
            try { return CoopConversationHudCodec.TryDeserialize(Convert.FromBase64String(encoded), out hud); }
            catch (FormatException) { return false; }
        }

        private static string EncodePose(CoopCampaignMapConversationPose pose)
        {
            if (pose == null) return string.Empty;
            if (!CoopCampaignMapConversationPoseCodec.TrySerialize(pose, out var bytes))
                throw new ArgumentException("Invalid conversation pose.");
            return Convert.ToBase64String(bytes);
        }

        private static bool TryReadPose(Dictionary<string, string> values, out CoopCampaignMapConversationPose pose)
        {
            pose = null;
            if (!values.TryGetValue("ConversationPose", out var encoded) ||
                encoded.Length > ((CoopCampaignMapConversationPoseCodec.MaxPayloadBytes + 2) / 3) * 4) return false;
            if (encoded.Length == 0) return true;
            try { return CoopCampaignMapConversationPoseCodec.TryDeserialize(Convert.FromBase64String(encoded), out pose); }
            catch (FormatException) { return false; }
        }

        private static string EncodeTableau(CoopCampaignMapConversationTableauState tableau)
        {
            if (tableau == null) return string.Empty;
            if (!CoopCampaignMapConversationTableauCodec.TrySerialize(tableau, out byte[] bytes))
                throw new ArgumentException("Invalid conversation tableau.");
            return Convert.ToBase64String(bytes);
        }

        private static bool TryReadTableau(Dictionary<string, string> values,
            out CoopCampaignMapConversationTableauState tableau)
        {
            tableau = null;
            if (!values.TryGetValue("ConversationTableau", out string encoded) ||
                encoded.Length > ((CoopCampaignMapConversationTableauCodec.MaxPayloadBytes + 2) / 3) * 4)
                return false;
            if (encoded.Length == 0) return true;
            try
            {
                return CoopCampaignMapConversationTableauCodec.TryDeserialize(Convert.FromBase64String(encoded), out tableau);
            }
            catch (FormatException) { return false; }
        }

        public static string[] Serialize(
            CoopCampaignMapPrototypeHostSnapshot snapshot)
        {
            if (snapshot == null)
                return Array.Empty<string>();

            IReadOnlyList<CoopCampaignMapPrototypeEntityState> visibleEntities =
                snapshot.VisibleEntities ??
                (IReadOnlyList<CoopCampaignMapPrototypeEntityState>)
                    Array.Empty<CoopCampaignMapPrototypeEntityState>();
            int visibleEntityCount = Math.Min(
                visibleEntities.Count,
                CoopCampaignMapPrototypeContract.MaxVisibleEntities);
            CoopCampaignMapConversationState conversation =
                snapshot.Conversation ??
                CoopCampaignMapPrototypeContract.CreateInactiveConversation();
            IReadOnlyList<CoopCampaignMapConversationOptionState>
                conversationOptions = conversation.Options ??
                    (IReadOnlyList<CoopCampaignMapConversationOptionState>)
                        Array.Empty<CoopCampaignMapConversationOptionState>();
            int conversationOptionCount = Math.Min(
                conversationOptions.Count,
                CoopCampaignMapPrototypeContract.MaxConversationOptions);
            var lines = new List<string>
            {
                "SchemaVersion=" + snapshot.SchemaVersion.ToString(CultureInfo.InvariantCulture),
                "SessionId=" + (snapshot.SessionId ?? string.Empty),
                "ContentProfileId=" + (snapshot.ContentProfileId ?? string.Empty),
                "Revision=" + snapshot.Revision.ToString(CultureInfo.InvariantCulture),
                "NormalizedX=" + snapshot.NormalizedX.ToString(CultureInfo.InvariantCulture),
                "NormalizedY=" + snapshot.NormalizedY.ToString(CultureInfo.InvariantCulture),
                "Heading=" + snapshot.Heading.ToString(CultureInfo.InvariantCulture),
                "NormalizedTimeOfDay=" + snapshot.NormalizedTimeOfDay.ToString(CultureInfo.InvariantCulture),
                "SeasonTimeFactor=" + snapshot.SeasonTimeFactor.ToString(CultureInfo.InvariantCulture),
                "SampleTimeMilliseconds=" + snapshot.SampleTimeMilliseconds.ToString(CultureInfo.InvariantCulture),
                "IsMoving=" + snapshot.IsMoving,
                "IsActive=" + snapshot.IsActive,
                "HasCamera=" + (snapshot.Camera != null),
                "MovementTarget=" + snapshot.MovementTarget,
                "VisibleEntitiesRevision=" + snapshot.VisibleEntitiesRevision.ToString(CultureInfo.InvariantCulture),
                "CatalogRevision=" + snapshot.CatalogRevision.ToString(CultureInfo.InvariantCulture),
                "DynamicRevision=" + snapshot.DynamicRevision.ToString(CultureInfo.InvariantCulture),
                "VisibleEntityCount=" + visibleEntityCount.ToString(CultureInfo.InvariantCulture),
                "ConversationRevision=" + conversation.Revision.ToString(CultureInfo.InvariantCulture),
                "ConversationIsActive=" + conversation.IsActive,
                "ConversationSpeakerName=" + EncodeText(conversation.SpeakerName),
                "ConversationDialogText=" + EncodeText(conversation.DialogText),
                "ConversationGoldText=" + EncodeText(conversation.GoldText),
                "ConversationContinueText=" + EncodeText(conversation.ContinueText),
                "ConversationOptionCount=" + conversationOptionCount.ToString(CultureInfo.InvariantCulture),
                "ConversationTableau=" + EncodeTableau(conversation.Tableau),
                "ConversationHud=" + EncodeHud(conversation.Hud),
                "ConversationPose=" + EncodePose(snapshot.ConversationPose),
                "PartyPoses=" + EncodePartyPoses(snapshot),
                "Feed=" + (CoopCampaignMapFeedCodec.TryEncodeBatch(snapshot.Feed, out var feed) ? feed : string.Empty),
                "MenuPresentation=" + EncodeMenu(snapshot),
                "MapBarPresentation=" + EncodeMapBar(snapshot),
                "BattleMarkers=" + EncodeBattleMarkers(snapshot),
                "Weather=" + (CoopCampaignMapWeatherCodec.TryEncodeText(snapshot.Revision, snapshot.Weather, out var weather) ? weather : string.Empty)
            };

            for (int index = 0; index < conversationOptionCount; index++)
            {
                CoopCampaignMapConversationOptionState option =
                    conversationOptions[index];
                string prefix = "ConversationOption." +
                                index.ToString(CultureInfo.InvariantCulture) + ".";
                lines.Add(prefix + "Text=" + EncodeText(option?.Text));
                lines.Add(prefix + "IsEnabled=" + (option?.IsEnabled ?? false));
                lines.Add(prefix + "IsSpecial=" + (option?.IsSpecial ?? false));
            }

            if (snapshot.Camera != null)
            {
                lines.Add("CameraOriginX=" + snapshot.Camera.OriginX.ToString(CultureInfo.InvariantCulture));
                lines.Add("CameraOriginY=" + snapshot.Camera.OriginY.ToString(CultureInfo.InvariantCulture));
                lines.Add("CameraOriginZ=" + snapshot.Camera.OriginZ.ToString(CultureInfo.InvariantCulture));
                lines.Add("CameraDirectionX=" + snapshot.Camera.DirectionX.ToString(CultureInfo.InvariantCulture));
                lines.Add("CameraDirectionY=" + snapshot.Camera.DirectionY.ToString(CultureInfo.InvariantCulture));
                lines.Add("CameraDirectionZ=" + snapshot.Camera.DirectionZ.ToString(CultureInfo.InvariantCulture));
                lines.Add("CameraUpX=" + snapshot.Camera.UpX.ToString(CultureInfo.InvariantCulture));
                lines.Add("CameraUpY=" + snapshot.Camera.UpY.ToString(CultureInfo.InvariantCulture));
                lines.Add("CameraUpZ=" + snapshot.Camera.UpZ.ToString(CultureInfo.InvariantCulture));
                lines.Add("CameraVerticalFov=" + snapshot.Camera.VerticalFov.ToString(CultureInfo.InvariantCulture));
            }

            for (int index = 0; index < visibleEntityCount; index++)
            {
                CoopCampaignMapPrototypeEntityState entity = visibleEntities[index];
                string prefix = "VisibleEntity." +
                                index.ToString(CultureInfo.InvariantCulture) + ".";
                lines.Add(prefix + "EntityId=" + EncodeText(entity?.EntityId));
                lines.Add(prefix + "DisplayName=" + EncodeText(entity?.DisplayName));
                lines.Add(prefix + "PartyNameplateNameText=" + EncodeText(entity?.PartyNameplateNameText));
                lines.Add(prefix + "Kind=" + (entity != null ? (int)entity.Kind : 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementNameplateSize=" + (entity != null ? (int)entity.SettlementNameplateSize : 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "NormalizedX=" + (entity?.NormalizedX ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "NormalizedY=" + (entity?.NormalizedY ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "Heading=" + (entity?.Heading ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "PartySize=" + (entity?.PartySize ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "IsPartyInformationHidden=" + (entity?.IsPartyInformationHidden ?? false));
                lines.Add(prefix + "IsSettlementTracked=" + (entity?.IsSettlementTracked ?? false));
                lines.Add(prefix + "SettlementRelation=" + (entity?.SettlementRelation ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementMapEventType=" + (entity?.SettlementMapEventType ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "IsSettlementInRange=" + (entity?.IsSettlementInRange ?? false));
                lines.Add(prefix + "PartyNameplateCountText=" + EncodeText(entity?.PartyNameplateCountText));
                lines.Add(prefix + "PartyNameplateExtraInfoText=" + EncodeText(entity?.PartyNameplateExtraInfoText));
                lines.Add(prefix + "PartyMovementSpeedText=" + EncodeText(entity?.PartyMovementSpeedText));
                lines.Add(prefix + "PartyNameplateFlags=" + (entity?.PartyNameplateFlags ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "PrimaryColor=" + (entity?.PrimaryColor ?? 0u).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SecondaryColor=" + (entity?.SecondaryColor ?? 0u).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "NameplateColor=" + (entity?.NameplateColor ?? uint.MaxValue).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "BannerCode=" + EncodeText(entity?.BannerCode));
                lines.Add(prefix + "VisualCharacterId=" + EncodeText(entity?.VisualCharacterId));
                lines.Add(prefix + "CultureId=" + EncodeText(entity?.CultureId));
                lines.Add(prefix + "PartyVisualKind=" + (entity != null ? (int)entity.PartyVisualKind : 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "QuestMarkerFlags=" + (entity?.QuestMarkerFlags ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementEventFlags=" + (entity?.SettlementEventFlags ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementEventOrder=" + (entity?.SettlementEventOrder ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementQuestOrder=" + (entity?.SettlementQuestOrder ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementLevelFlags=" + (entity?.SettlementLevelFlags ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementWallStates=" + EncodeText(entity?.SettlementWallStates));
                lines.Add(prefix + "SettlementPartyBadges=" + EncodeText(entity?.SettlementPartyBadges));
                lines.Add(prefix + "HoverDecal=" + EncodeText(entity?.HoverDecal));
                lines.Add(prefix + "PartyPresentation=" + EncodeText(entity?.PartyPresentation));
                lines.Add(prefix + "SettlementPreparationState=" + (entity?.SettlementPreparationState ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementRaidState=" + (entity?.SettlementRaidState ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementProductionIconId=" + EncodeText(entity?.SettlementProductionIconId));
                SerializeAgentVisual(
                    lines,
                    prefix + "HumanVisual.",
                    entity?.HumanVisual);
                SerializeAgentVisual(
                    lines,
                    prefix + "MountVisual.",
                    entity?.MountVisual);
                SerializeAgentVisual(
                    lines,
                    prefix + "CaravanMountVisual.",
                    entity?.CaravanMountVisual);
            }

            lines.Add(
                "UpdatedUtc=" +
                snapshot.UpdatedUtc.ToUniversalTime().ToString(
                    "O",
                    CultureInfo.InvariantCulture));
            return lines.ToArray();
        }

        public static bool TryParse(
            IEnumerable<string> lines,
            out CoopCampaignMapPrototypeHostSnapshot snapshot,
            out string reason)
        {
            snapshot = null;
            reason = null;
            if (lines == null)
                return Fail("missing-lines", out reason);

            var values = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (string rawLine in lines)
            {
                if (string.IsNullOrWhiteSpace(rawLine))
                    continue;

                int separatorIndex = rawLine.IndexOf('=');
                if (separatorIndex <= 0)
                    continue;

                string key = rawLine.Substring(0, separatorIndex).Trim();
                string value = rawLine.Substring(separatorIndex + 1).Trim();
                if (!string.IsNullOrWhiteSpace(key))
                    values[key] = value;
            }

            if (!TryReadInt(values, "SchemaVersion", out int schemaVersion) ||
                !values.TryGetValue("SessionId", out string sessionId) ||
                !values.TryGetValue("ContentProfileId", out string contentProfileId) ||
                !TryReadInt(values, "Revision", out int revision) ||
                !TryReadInt(values, "NormalizedX", out int normalizedX) ||
                !TryReadInt(values, "NormalizedY", out int normalizedY) ||
                !TryReadInt(values, "Heading", out int heading) ||
                !TryReadInt(values, "NormalizedTimeOfDay", out int normalizedTimeOfDay) ||
                !TryReadInt(values, "SeasonTimeFactor", out int seasonTimeFactor) ||
                !TryReadInt(values, "SampleTimeMilliseconds", out int sampleTimeMilliseconds) ||
                !TryReadBool(values, "IsMoving", out bool isMoving) ||
                !TryReadBool(values, "IsActive", out bool isActive) ||
                !TryReadBool(values, "HasCamera", out bool hasCamera) ||
                !values.TryGetValue("MovementTarget", out string movementTarget) ||
                !CoopCampaignMapMovementTargetCodec.TryDecode(movementTarget, out _) ||
                !TryReadInt(values, "VisibleEntitiesRevision", out int visibleEntitiesRevision) ||
                !TryReadInt(values, "CatalogRevision", out int catalogRevision) ||
                !TryReadInt(values, "DynamicRevision", out int dynamicRevision) ||
                !TryReadInt(values, "VisibleEntityCount", out int visibleEntityCount) ||
                !TryReadInt(values, "ConversationRevision", out int conversationRevision) ||
                !TryReadBool(values, "ConversationIsActive", out bool conversationIsActive) ||
                !TryReadText(values, "ConversationSpeakerName", out string conversationSpeakerName) ||
                !TryReadText(values, "ConversationDialogText", out string conversationDialogText) ||
                !TryReadText(values, "ConversationGoldText", out string conversationGoldText) ||
                !TryReadText(values, "ConversationContinueText", out string conversationContinueText) ||
                !TryReadInt(values, "ConversationOptionCount", out int conversationOptionCount) ||
                !TryReadTableau(values, out var conversationTableau) ||
                !TryReadHud(values, out var conversationHud) ||
                !TryReadPose(values, out var conversationPose) ||
                !values.TryGetValue("PartyPoses", out var encodedPartyPoses) ||
                !CoopCampaignMapPartyPoseBatchCodec.TryDecode(encodedPartyPoses, out var partyPoses) ||
                !CoopCampaignMapPartyPoseBatchCodec.IsBound(partyPoses, sessionId, revision,
                    catalogRevision, conversationIsActive) ||
                !TryReadMenu(values, revision, out var menuPresentation) ||
                !TryReadMapBar(values, revision, out var mapBarPresentation) ||
                !TryReadBattleMarkers(values, revision, out var battleMarkers) ||
                !TryReadDateTime(values, "UpdatedUtc", out DateTime updatedUtc))
            {
                return Fail("malformed", out reason);
            }

            if (visibleEntityCount < 0 ||
                visibleEntityCount > CoopCampaignMapPrototypeContract.MaxVisibleEntities ||
                visibleEntitiesRevision < 0 ||
                conversationOptionCount < 0 ||
                conversationOptionCount >
                    CoopCampaignMapPrototypeContract.MaxConversationOptions)
            {
                return Fail("malformed-visible-entity-header", out reason);
            }

            var conversation = new CoopCampaignMapConversationState
            {
                Revision = conversationRevision,
                IsActive = conversationIsActive,
                SpeakerName = conversationSpeakerName,
                DialogText = conversationDialogText,
                GoldText = conversationGoldText,
                ContinueText = conversationContinueText,
                Tableau = conversationTableau,
                Hud = conversationHud
            };
            for (int index = 0; index < conversationOptionCount; index++)
            {
                string prefix = "ConversationOption." +
                                index.ToString(CultureInfo.InvariantCulture) + ".";
                if (!TryReadText(values, prefix + "Text", out string text) ||
                    !TryReadBool(values, prefix + "IsEnabled", out bool isEnabled) ||
                    !TryReadBool(values, prefix + "IsSpecial", out bool isSpecial))
                {
                    return Fail("malformed-conversation-option", out reason);
                }
                conversation.Options.Add(
                    new CoopCampaignMapConversationOptionState
                    {
                        Text = text,
                        IsEnabled = isEnabled,
                        IsSpecial = isSpecial
                    });
            }
            if (!CoopCampaignMapPrototypeContract.TryValidateConversationState(
                    conversation,
                    out reason))
            {
                return false;
            }
            if (conversationPose != null &&
                (!CoopCampaignMapConversationPoseCodec.Matches(conversationPose, conversation) ||
                 conversationPose.Sequence != revision)) return Fail("conversation-pose-binding", out reason);

            CoopCampaignMapPrototypeCameraState camera = null;
            if (hasCamera)
            {
                if (!TryReadInt(values, "CameraOriginX", out int cameraOriginX) ||
                    !TryReadInt(values, "CameraOriginY", out int cameraOriginY) ||
                    !TryReadInt(values, "CameraOriginZ", out int cameraOriginZ) ||
                    !TryReadInt(values, "CameraDirectionX", out int cameraDirectionX) ||
                    !TryReadInt(values, "CameraDirectionY", out int cameraDirectionY) ||
                    !TryReadInt(values, "CameraDirectionZ", out int cameraDirectionZ) ||
                    !TryReadInt(values, "CameraUpX", out int cameraUpX) ||
                    !TryReadInt(values, "CameraUpY", out int cameraUpY) ||
                    !TryReadInt(values, "CameraUpZ", out int cameraUpZ) ||
                    !TryReadInt(values, "CameraVerticalFov", out int cameraVerticalFov))
                {
                    return Fail("malformed-camera", out reason);
                }

                camera = new CoopCampaignMapPrototypeCameraState
                {
                    OriginX = cameraOriginX,
                    OriginY = cameraOriginY,
                    OriginZ = cameraOriginZ,
                    DirectionX = cameraDirectionX,
                    DirectionY = cameraDirectionY,
                    DirectionZ = cameraDirectionZ,
                    UpX = cameraUpX,
                    UpY = cameraUpY,
                    UpZ = cameraUpZ,
                    VerticalFov = cameraVerticalFov
                };
                if (!CoopCampaignMapPrototypeContract.IsValidCameraState(camera))
                    return Fail("invalid-camera", out reason);
            }

            var visibleEntities =
                new List<CoopCampaignMapPrototypeEntityState>(visibleEntityCount);
            for (int index = 0; index < visibleEntityCount; index++)
            {
                string prefix = "VisibleEntity." +
                                index.ToString(CultureInfo.InvariantCulture) + ".";
                if (!values.TryGetValue(prefix + "EntityId", out string encodedEntityId) ||
                    !values.TryGetValue(prefix + "DisplayName", out string encodedDisplayName) ||
                    !TryDecodeText(encodedEntityId, out string entityId) ||
                    !TryDecodeText(encodedDisplayName, out string displayName) ||
                    !TryReadText(values, prefix + "PartyNameplateNameText", out string nameplateName) ||
                    !TryReadInt(values, prefix + "Kind", out int kind) ||
                    !TryReadInt(values, prefix + "SettlementNameplateSize", out int settlementNameplateSize) ||
                    !TryReadInt(values, prefix + "NormalizedX", out int entityX) ||
                    !TryReadInt(values, prefix + "NormalizedY", out int entityY) ||
                    !TryReadInt(values, prefix + "Heading", out int entityHeading) ||
                    !TryReadInt(values, prefix + "PartySize", out int partySize) ||
                    !TryReadBool(values, prefix + "IsPartyInformationHidden", out bool informationHidden) ||
                    !TryReadText(values, prefix + "PartyNameplateCountText", out string nameplateCount) ||
                    !TryReadText(values, prefix + "PartyNameplateExtraInfoText", out string nameplateExtra) ||
                    !TryReadText(values, prefix + "PartyMovementSpeedText", out string speedText) ||
                    !TryReadInt(values, prefix + "PartyNameplateFlags", out int nameplateFlags) ||
                    !TryReadUInt(values, prefix + "PrimaryColor", out uint primaryColor) ||
                    !TryReadUInt(values, prefix + "SecondaryColor", out uint secondaryColor) ||
                    !TryReadUInt(values, prefix + "NameplateColor", out uint nameplateColor) ||
                    !values.TryGetValue(prefix + "BannerCode", out string encodedBannerCode) ||
                    !TryDecodeText(encodedBannerCode, out string bannerCode) ||
                    !values.TryGetValue(prefix + "VisualCharacterId", out string encodedVisualCharacterId) ||
                    !TryDecodeText(encodedVisualCharacterId, out string visualCharacterId) ||
                    !values.TryGetValue(prefix + "CultureId", out string encodedCultureId) ||
                    !TryDecodeText(encodedCultureId, out string cultureId) ||
                    !TryReadInt(values, prefix + "PartyVisualKind", out int partyVisualKind) ||
                    !TryReadInt(values, prefix + "QuestMarkerFlags", out int questMarkerFlags) ||
                    !TryReadBool(values, prefix + "IsSettlementTracked", out bool settlementTracked) ||
                    !TryReadInt(values, prefix + "SettlementRelation", out int settlementRelation) ||
                    !TryReadInt(values, prefix + "SettlementMapEventType", out int settlementMapEventType) ||
                    !TryReadBool(values, prefix + "IsSettlementInRange", out bool settlementInRange) ||
                    !TryReadInt(values, prefix + "SettlementEventFlags", out int settlementEventFlags) ||
                    !TryReadInt(values, prefix + "SettlementEventOrder", out int settlementEventOrder) ||
                    !TryReadInt(values, prefix + "SettlementQuestOrder", out int settlementQuestOrder) ||
                    !TryReadInt(values, prefix + "SettlementLevelFlags", out int settlementLevelFlags) ||
                    !TryReadText(values, prefix + "SettlementWallStates", out string settlementWallStates) ||
                    !TryReadText(values, prefix + "SettlementPartyBadges", out string settlementPartyBadges) ||
                    !TryReadText(values, prefix + "HoverDecal", out string hoverDecal) ||
                    !TryReadText(values, prefix + "PartyPresentation", out string partyPresentation) ||
                    !TryReadInt(values, prefix + "SettlementPreparationState", out int settlementPreparationState) ||
                    !TryReadInt(values, prefix + "SettlementRaidState", out int settlementRaidState) ||
                    !TryReadText(values, prefix + "SettlementProductionIconId", out string settlementProductionIconId) ||
                    !TryParseAgentVisual(
                        values,
                        prefix + "HumanVisual.",
                        out CoopCampaignMapPrototypeAgentVisualState humanVisual) ||
                    !TryParseAgentVisual(
                        values,
                        prefix + "MountVisual.",
                        out CoopCampaignMapPrototypeAgentVisualState mountVisual) ||
                    !TryParseAgentVisual(
                        values,
                        prefix + "CaravanMountVisual.",
                        out CoopCampaignMapPrototypeAgentVisualState caravanMountVisual))
                {
                    return Fail("malformed-visible-entity", out reason);
                }

                var entity = new CoopCampaignMapPrototypeEntityState
                {
                    EntityId = entityId,
                    DisplayName = displayName,
                    PartyNameplateNameText = nameplateName,
                    Kind = (CoopCampaignMapPrototypeEntityKind)kind,
                    SettlementNameplateSize =
                        (CoopCampaignMapPrototypeSettlementNameplateSize)
                            settlementNameplateSize,
                    NormalizedX = entityX,
                    NormalizedY = entityY,
                    Heading = entityHeading,
                    PartySize = partySize,
                    IsPartyInformationHidden = informationHidden,
                    PartyNameplateCountText = nameplateCount,
                    PartyNameplateExtraInfoText = nameplateExtra,
                    PartyMovementSpeedText = speedText,
                    PartyNameplateFlags = nameplateFlags,
                    PrimaryColor = primaryColor,
                    SecondaryColor = secondaryColor,
                    NameplateColor = nameplateColor,
                    BannerCode = bannerCode,
                    VisualCharacterId = visualCharacterId,
                    CultureId = cultureId,
                    PartyVisualKind =
                        (CoopCampaignMapPrototypePartyVisualKind)partyVisualKind,
                    QuestMarkerFlags = questMarkerFlags,
                    SettlementEventFlags = settlementEventFlags,
                    SettlementEventOrder = settlementEventOrder,
                    SettlementQuestOrder = settlementQuestOrder,
                    SettlementLevelFlags = settlementLevelFlags,
                    SettlementWallStates = settlementWallStates,
                    SettlementPartyBadges = settlementPartyBadges,
                    HoverDecal = hoverDecal,
                    PartyPresentation = partyPresentation,
                    SettlementPreparationState = settlementPreparationState,
                    SettlementRaidState = settlementRaidState,
                    IsSettlementTracked = settlementTracked,
                    SettlementRelation = settlementRelation,
                    SettlementMapEventType = settlementMapEventType,
                    IsSettlementInRange = settlementInRange,
                    SettlementProductionIconId = settlementProductionIconId,
                    HumanVisual = humanVisual,
                    MountVisual = mountVisual,
                    CaravanMountVisual = caravanMountVisual
                };
                if (!CoopCampaignMapPrototypeContract.IsValidVisibleEntity(entity))
                    return Fail("invalid-visible-entity", out reason);
                visibleEntities.Add(entity);
            }

            if (!CoopCampaignMapPrototypeContract.TryValidateVisibleEntities(
                    visibleEntities,
                    out reason))
            {
                return false;
            }

            snapshot = new CoopCampaignMapPrototypeHostSnapshot
            {
                ContentProfileId = contentProfileId,
                SchemaVersion = schemaVersion,
                SessionId = sessionId,
                Revision = revision,
                NormalizedX = normalizedX,
                NormalizedY = normalizedY,
                Heading = heading,
                NormalizedTimeOfDay = normalizedTimeOfDay,
                SeasonTimeFactor = seasonTimeFactor,
                SampleTimeMilliseconds = sampleTimeMilliseconds,
                IsMoving = isMoving,
                IsActive = isActive,
                VisibleEntitiesRevision = visibleEntitiesRevision,
                CatalogRevision = catalogRevision,
                DynamicRevision = dynamicRevision,
                VisibleEntities = visibleEntities,
                Camera = camera,
                MovementTarget = movementTarget,
                Conversation = conversation,
                Menu = menuPresentation,
                MapBar = mapBarPresentation,
                BattleMarkers = battleMarkers,
                ConversationPose = conversationPose,
                PartyPoses = partyPoses,
                // Optional: an unreadable feed never rejects the map publication.
                Feed = values.TryGetValue("Feed", out var encodedFeed) &&
                    CoopCampaignMapFeedCodec.TryDecodeBatch(encodedFeed, out var feed)
                    ? feed : Array.Empty<CoopCampaignMapFeedEntry>(),
                // Optional: unreadable weather never rejects the map publication.
                Weather = values.TryGetValue("Weather", out var encodedWeather) &&
                    CoopCampaignMapWeatherCodec.TryDecodeText(encodedWeather, revision, out var weather)
                    ? weather : null,
                UpdatedUtc = updatedUtc
            };
            return true;
        }

        public static string[] SerializeCatalog(
            CoopCampaignMapPrototypeCatalogSnapshot snapshot)
        {
            if (snapshot == null)
                return Array.Empty<string>();

            IReadOnlyList<CoopCampaignMapPrototypeCatalogEntityState> entities =
                snapshot.Entities ??
                (IReadOnlyList<CoopCampaignMapPrototypeCatalogEntityState>)
                    Array.Empty<CoopCampaignMapPrototypeCatalogEntityState>();
            int count = Math.Min(
                entities.Count,
                CoopCampaignMapPrototypeContract.MaxCatalogEntities);
            var lines = new List<string>
            {
                "SchemaVersion=" + snapshot.SchemaVersion.ToString(CultureInfo.InvariantCulture),
                "SessionId=" + (snapshot.SessionId ?? string.Empty),
                "Revision=" + snapshot.Revision.ToString(CultureInfo.InvariantCulture),
                "EntityCount=" + count.ToString(CultureInfo.InvariantCulture)
            };

            for (int index = 0; index < count; index++)
            {
                CoopCampaignMapPrototypeCatalogEntityState entity = entities[index];
                string prefix = "Entity." +
                                index.ToString(CultureInfo.InvariantCulture) + ".";
                lines.Add(prefix + "EntityId=" + EncodeText(entity?.EntityId));
                lines.Add(prefix + "DisplayName=" + EncodeText(entity?.DisplayName));
                lines.Add(prefix + "PartyNameplateNameText=" + EncodeText(entity?.PartyNameplateNameText));
                lines.Add(prefix + "Kind=" + (entity != null ? (int)entity.Kind : 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementNameplateSize=" + (entity != null ? (int)entity.SettlementNameplateSize : 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementKind=" + (entity != null ? (int)entity.SettlementKind : 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "PrimaryColor=" + (entity?.PrimaryColor ?? 0u).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SecondaryColor=" + (entity?.SecondaryColor ?? 0u).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "NameplateColor=" + (entity?.NameplateColor ?? uint.MaxValue).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "BannerCode=" + EncodeText(entity?.BannerCode));
                lines.Add(prefix + "VisualCharacterId=" + EncodeText(entity?.VisualCharacterId));
                lines.Add(prefix + "CultureId=" + EncodeText(entity?.CultureId));
                lines.Add(prefix + "PartyVisualKind=" + (entity != null ? (int)entity.PartyVisualKind : 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "FactionId=" + EncodeText(entity?.FactionId));
                lines.Add(prefix + "FactionName=" + EncodeText(entity?.FactionName));
                lines.Add(prefix + "OwnerName=" + EncodeText(entity?.OwnerName));
                lines.Add(prefix + "LeaderName=" + EncodeText(entity?.LeaderName));
                lines.Add(prefix + "ArmyId=" + EncodeText(entity?.ArmyId));
                lines.Add(prefix + "ArmyName=" + EncodeText(entity?.ArmyName));
                lines.Add(prefix + "IsArmyLeader=" + (entity?.IsArmyLeader ?? false));
                lines.Add(prefix + "SelectionRadius=" + (entity?.SelectionRadius ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementLevelFlags=" + (entity?.SettlementLevelFlags ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementWallStates=" + EncodeText(entity?.SettlementWallStates));
                lines.Add(prefix + "SettlementPartyBadges=" + EncodeText(entity?.SettlementPartyBadges));
                lines.Add(prefix + "HoverDecal=" + EncodeText(entity?.HoverDecal));
                lines.Add(prefix + "PartyPresentation=" + EncodeText(entity?.PartyPresentation));
                lines.Add(prefix + "SettlementPreparationState=" + (entity?.SettlementPreparationState ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementRaidState=" + (entity?.SettlementRaidState ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementProductionIconId=" + EncodeText(entity?.SettlementProductionIconId));
                SerializeAgentVisual(lines, prefix + "HumanVisual.", entity?.HumanVisual);
                SerializeAgentVisual(lines, prefix + "MountVisual.", entity?.MountVisual);
                SerializeAgentVisual(lines, prefix + "CaravanMountVisual.", entity?.CaravanMountVisual);
            }

            lines.Add("UpdatedUtc=" + snapshot.UpdatedUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            return lines.ToArray();
        }

        public static bool TryParseCatalog(
            IEnumerable<string> lines,
            out CoopCampaignMapPrototypeCatalogSnapshot snapshot,
            out string reason)
        {
            snapshot = null;
            if (!TryParseValues(lines, out Dictionary<string, string> values, out reason) ||
                !TryReadInt(values, "SchemaVersion", out int schemaVersion) ||
                !values.TryGetValue("SessionId", out string sessionId) ||
                !TryReadInt(values, "Revision", out int revision) ||
                !TryReadInt(values, "EntityCount", out int count) ||
                !TryReadDateTime(values, "UpdatedUtc", out DateTime updatedUtc) ||
                count < 0 ||
                count > CoopCampaignMapPrototypeContract.MaxCatalogEntities)
            {
                return Fail("malformed-catalog", out reason);
            }

            var entities = new List<CoopCampaignMapPrototypeCatalogEntityState>(count);
            for (int index = 0; index < count; index++)
            {
                string prefix = "Entity." + index.ToString(CultureInfo.InvariantCulture) + ".";
                if (!TryReadText(values, prefix + "EntityId", out string entityId) ||
                    !TryReadText(values, prefix + "DisplayName", out string displayName) ||
                    !TryReadText(values, prefix + "PartyNameplateNameText", out string nameplateName) ||
                    !TryReadInt(values, prefix + "Kind", out int kind) ||
                    !TryReadInt(values, prefix + "SettlementNameplateSize", out int nameplateSize) ||
                    !TryReadInt(values, prefix + "SettlementKind", out int settlementKind) ||
                    !TryReadUInt(values, prefix + "PrimaryColor", out uint primaryColor) ||
                    !TryReadUInt(values, prefix + "SecondaryColor", out uint secondaryColor) ||
                    !TryReadUInt(values, prefix + "NameplateColor", out uint nameplateColor) ||
                    !TryReadText(values, prefix + "BannerCode", out string bannerCode) ||
                    !TryReadText(values, prefix + "VisualCharacterId", out string characterId) ||
                    !TryReadText(values, prefix + "CultureId", out string cultureId) ||
                    !TryReadInt(values, prefix + "PartyVisualKind", out int visualKind) ||
                    !TryReadText(values, prefix + "FactionId", out string factionId) ||
                    !TryReadText(values, prefix + "FactionName", out string factionName) ||
                    !TryReadText(values, prefix + "OwnerName", out string ownerName) ||
                    !TryReadText(values, prefix + "LeaderName", out string leaderName) ||
                    !TryReadText(values, prefix + "ArmyId", out string armyId) ||
                    !TryReadText(values, prefix + "ArmyName", out string armyName) ||
                    !TryReadBool(values, prefix + "IsArmyLeader", out bool isArmyLeader) ||
                    !TryReadInt(values, prefix + "SelectionRadius", out int selectionRadius) ||
                    !TryReadInt(values, prefix + "SettlementLevelFlags", out int settlementLevelFlags) ||
                    !TryReadText(values, prefix + "SettlementWallStates", out string settlementWallStates) ||
                    !TryReadText(values, prefix + "SettlementPartyBadges", out string settlementPartyBadges) ||
                    !TryReadText(values, prefix + "HoverDecal", out string hoverDecal) ||
                    !TryReadText(values, prefix + "PartyPresentation", out string partyPresentation) ||
                    !TryReadInt(values, prefix + "SettlementPreparationState", out int settlementPreparationState) ||
                    !TryReadInt(values, prefix + "SettlementRaidState", out int settlementRaidState) ||
                    !TryReadText(values, prefix + "SettlementProductionIconId", out string settlementProductionIconId) ||
                    !TryParseAgentVisual(values, prefix + "HumanVisual.", out CoopCampaignMapPrototypeAgentVisualState humanVisual) ||
                    !TryParseAgentVisual(values, prefix + "MountVisual.", out CoopCampaignMapPrototypeAgentVisualState mountVisual) ||
                    !TryParseAgentVisual(values, prefix + "CaravanMountVisual.", out CoopCampaignMapPrototypeAgentVisualState caravanMountVisual))
                {
                    return Fail("malformed-catalog-entity", out reason);
                }

                var entity = new CoopCampaignMapPrototypeCatalogEntityState
                {
                    EntityId = entityId,
                    DisplayName = displayName,
                    PartyNameplateNameText = nameplateName,
                    Kind = (CoopCampaignMapPrototypeEntityKind)kind,
                    SettlementNameplateSize = (CoopCampaignMapPrototypeSettlementNameplateSize)nameplateSize,
                    SettlementKind = (CoopCampaignMapPrototypeSettlementKind)settlementKind,
                    PrimaryColor = primaryColor,
                    SecondaryColor = secondaryColor,
                    NameplateColor = nameplateColor,
                    BannerCode = bannerCode,
                    VisualCharacterId = characterId,
                    CultureId = cultureId,
                    PartyVisualKind = (CoopCampaignMapPrototypePartyVisualKind)visualKind,
                    FactionId = factionId,
                    FactionName = factionName,
                    OwnerName = ownerName,
                    LeaderName = leaderName,
                    ArmyId = armyId,
                    ArmyName = armyName,
                    IsArmyLeader = isArmyLeader,
                    SelectionRadius = selectionRadius,
                    SettlementLevelFlags = settlementLevelFlags,
                    SettlementWallStates = settlementWallStates,
                    SettlementPartyBadges = settlementPartyBadges,
                    HoverDecal = hoverDecal,
                    PartyPresentation = partyPresentation,
                    SettlementPreparationState = settlementPreparationState,
                    SettlementRaidState = settlementRaidState,
                    SettlementProductionIconId = settlementProductionIconId,
                    HumanVisual = humanVisual,
                    MountVisual = mountVisual,
                    CaravanMountVisual = caravanMountVisual
                };
                if (!CoopCampaignMapPrototypeContract.IsValidCatalogEntity(entity))
                    return Fail("invalid-catalog-entity", out reason);
                entities.Add(entity);
            }

            snapshot = new CoopCampaignMapPrototypeCatalogSnapshot
            {
                SchemaVersion = schemaVersion,
                SessionId = sessionId,
                Revision = revision,
                Entities = entities,
                UpdatedUtc = updatedUtc
            };
            return CoopCampaignMapPrototypeContract.TryValidateCatalogSnapshot(snapshot, out reason);
        }

        public static string[] SerializeDynamic(
            CoopCampaignMapPrototypeDynamicSnapshot snapshot)
        {
            if (snapshot == null)
                return Array.Empty<string>();

            IReadOnlyList<CoopCampaignMapPrototypeDynamicEntityState> entities =
                snapshot.Entities ??
                (IReadOnlyList<CoopCampaignMapPrototypeDynamicEntityState>)
                    Array.Empty<CoopCampaignMapPrototypeDynamicEntityState>();
            int count = Math.Min(entities.Count, CoopCampaignMapPrototypeContract.MaxDynamicEntities);
            var lines = new List<string>
            {
                "SchemaVersion=" + snapshot.SchemaVersion.ToString(CultureInfo.InvariantCulture),
                "SessionId=" + (snapshot.SessionId ?? string.Empty),
                "Revision=" + snapshot.Revision.ToString(CultureInfo.InvariantCulture),
                "EntityCount=" + count.ToString(CultureInfo.InvariantCulture)
            };
            for (int index = 0; index < count; index++)
            {
                CoopCampaignMapPrototypeDynamicEntityState entity = entities[index];
                string prefix = "Entity." + index.ToString(CultureInfo.InvariantCulture) + ".";
                lines.Add(prefix + "EntityId=" + EncodeText(entity?.EntityId));
                lines.Add(prefix + "NormalizedX=" + (entity?.NormalizedX ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "NormalizedY=" + (entity?.NormalizedY ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "Heading=" + (entity?.Heading ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "PartySize=" + (entity?.PartySize ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "IsPartyInformationHidden=" + (entity?.IsPartyInformationHidden ?? false));
                lines.Add(prefix + "PartyNameplateCountText=" + EncodeText(entity?.PartyNameplateCountText));
                lines.Add(prefix + "PartyNameplateExtraInfoText=" + EncodeText(entity?.PartyNameplateExtraInfoText));
                lines.Add(prefix + "PartyMovementSpeedText=" + EncodeText(entity?.PartyMovementSpeedText));
                lines.Add(prefix + "PartyNameplateFlags=" + (entity?.PartyNameplateFlags ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "IsVisible=" + (entity?.IsVisible ?? false));
                lines.Add(prefix + "IsSettlementTracked=" + (entity?.IsSettlementTracked ?? false));
                lines.Add(prefix + "SettlementRelation=" + (entity?.SettlementRelation ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementMapEventType=" + (entity?.SettlementMapEventType ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "IsSettlementInRange=" + (entity?.IsSettlementInRange ?? false));
                lines.Add(prefix + "IsMoving=" + (entity?.IsMoving ?? false));
                lines.Add(prefix + "ArmyPartyCount=" + (entity?.ArmyPartyCount ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "ArmyTotalSize=" + (entity?.ArmyTotalSize ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "ArmyCohesion=" + (entity?.ArmyCohesion ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "AppearanceRevision=" + (entity?.AppearanceRevision ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "InformationRevision=" + (entity?.InformationRevision ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "QuestMarkerFlags=" + (entity?.QuestMarkerFlags ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementEventFlags=" + (entity?.SettlementEventFlags ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementEventOrder=" + (entity?.SettlementEventOrder ?? 0).ToString(CultureInfo.InvariantCulture));
                lines.Add(prefix + "SettlementQuestOrder=" + (entity?.SettlementQuestOrder ?? 0).ToString(CultureInfo.InvariantCulture));
            }
            lines.Add("UpdatedUtc=" + snapshot.UpdatedUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
            return lines.ToArray();
        }

        public static bool TryParseDynamic(
            IEnumerable<string> lines,
            out CoopCampaignMapPrototypeDynamicSnapshot snapshot,
            out string reason)
        {
            snapshot = null;
            if (!TryParseValues(lines, out Dictionary<string, string> values, out reason) ||
                !TryReadInt(values, "SchemaVersion", out int schemaVersion) ||
                !values.TryGetValue("SessionId", out string sessionId) ||
                !TryReadInt(values, "Revision", out int revision) ||
                !TryReadInt(values, "EntityCount", out int count) ||
                !TryReadDateTime(values, "UpdatedUtc", out DateTime updatedUtc) ||
                count < 0 ||
                count > CoopCampaignMapPrototypeContract.MaxDynamicEntities)
            {
                return Fail("malformed-dynamic", out reason);
            }

            var entities = new List<CoopCampaignMapPrototypeDynamicEntityState>(count);
            for (int index = 0; index < count; index++)
            {
                string prefix = "Entity." + index.ToString(CultureInfo.InvariantCulture) + ".";
                if (!TryReadText(values, prefix + "EntityId", out string entityId) ||
                    !TryReadInt(values, prefix + "NormalizedX", out int normalizedX) ||
                    !TryReadInt(values, prefix + "NormalizedY", out int normalizedY) ||
                    !TryReadInt(values, prefix + "Heading", out int heading) ||
                    !TryReadInt(values, prefix + "PartySize", out int partySize) ||
                    !TryReadBool(values, prefix + "IsPartyInformationHidden", out bool informationHidden) ||
                    !TryReadText(values, prefix + "PartyNameplateCountText", out string nameplateCount) ||
                    !TryReadText(values, prefix + "PartyNameplateExtraInfoText", out string nameplateExtra) ||
                    !TryReadText(values, prefix + "PartyMovementSpeedText", out string speedText) ||
                    !TryReadInt(values, prefix + "PartyNameplateFlags", out int nameplateFlags) ||
                    !TryReadBool(values, prefix + "IsVisible", out bool isVisible) ||
                    !TryReadBool(values, prefix + "IsMoving", out bool isMoving) ||
                    !TryReadInt(values, prefix + "ArmyPartyCount", out int armyPartyCount) ||
                    !TryReadInt(values, prefix + "ArmyTotalSize", out int armyTotalSize) ||
                    !TryReadInt(values, prefix + "ArmyCohesion", out int armyCohesion) ||
                    !TryReadInt(values, prefix + "AppearanceRevision", out int appearanceRevision) ||
                    !TryReadInt(values, prefix + "InformationRevision", out int informationRevision) ||
                    !TryReadInt(values, prefix + "QuestMarkerFlags", out int questMarkerFlags) ||
                    !TryReadBool(values, prefix + "IsSettlementTracked", out bool settlementTracked) ||
                    !TryReadInt(values, prefix + "SettlementRelation", out int settlementRelation) ||
                    !TryReadInt(values, prefix + "SettlementMapEventType", out int settlementMapEventType) ||
                    !TryReadBool(values, prefix + "IsSettlementInRange", out bool settlementInRange) ||
                    !TryReadInt(values, prefix + "SettlementEventFlags", out int settlementEventFlags) ||
                    !TryReadInt(values, prefix + "SettlementEventOrder", out int settlementEventOrder) ||
                    !TryReadInt(values, prefix + "SettlementQuestOrder", out int settlementQuestOrder))
                {
                    return Fail("malformed-dynamic-entity", out reason);
                }

                var entity = new CoopCampaignMapPrototypeDynamicEntityState
                {
                    EntityId = entityId,
                    NormalizedX = normalizedX,
                    NormalizedY = normalizedY,
                    Heading = heading,
                    PartySize = partySize,
                    IsPartyInformationHidden = informationHidden,
                    PartyNameplateCountText = nameplateCount,
                    PartyNameplateExtraInfoText = nameplateExtra,
                    PartyMovementSpeedText = speedText,
                    PartyNameplateFlags = nameplateFlags,
                    IsVisible = isVisible,
                    IsMoving = isMoving,
                    ArmyPartyCount = armyPartyCount,
                    ArmyTotalSize = armyTotalSize,
                    ArmyCohesion = armyCohesion,
                    AppearanceRevision = appearanceRevision,
                    InformationRevision = informationRevision,
                    QuestMarkerFlags = questMarkerFlags,
                    SettlementEventFlags = settlementEventFlags,
                    SettlementEventOrder = settlementEventOrder,
                    SettlementQuestOrder = settlementQuestOrder,
                    IsSettlementTracked = settlementTracked,
                    SettlementRelation = settlementRelation,
                    SettlementMapEventType = settlementMapEventType,
                    IsSettlementInRange = settlementInRange
                };
                if (!CoopCampaignMapPrototypeContract.IsValidDynamicEntity(entity))
                    return Fail("invalid-dynamic-entity", out reason);
                entities.Add(entity);
            }

            snapshot = new CoopCampaignMapPrototypeDynamicSnapshot
            {
                SchemaVersion = schemaVersion,
                SessionId = sessionId,
                Revision = revision,
                Entities = entities,
                UpdatedUtc = updatedUtc
            };
            return CoopCampaignMapPrototypeContract.TryValidateDynamicSnapshot(snapshot, out reason);
        }

        private static bool TryParseValues(
            IEnumerable<string> lines,
            out Dictionary<string, string> values,
            out string reason)
        {
            values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            reason = null;
            if (lines == null)
                return Fail("missing-lines", out reason);
            foreach (string rawLine in lines)
            {
                if (string.IsNullOrWhiteSpace(rawLine))
                    continue;
                int separator = rawLine.IndexOf('=');
                if (separator <= 0)
                    continue;
                string key = rawLine.Substring(0, separator).Trim();
                if (key.Length != 0)
                    values[key] = rawLine.Substring(separator + 1).Trim();
            }
            return true;
        }

        private static bool TryReadText(
            IReadOnlyDictionary<string, string> values,
            string key,
            out string value)
        {
            value = null;
            return values.TryGetValue(key, out string encoded) &&
                   TryDecodeText(encoded, out value);
        }

        private static bool TryReadInt(
            IReadOnlyDictionary<string, string> values,
            string key,
            out int value)
        {
            value = 0;
            return values.TryGetValue(key, out string rawValue) &&
                   int.TryParse(
                       rawValue,
                       NumberStyles.Integer,
                       CultureInfo.InvariantCulture,
                       out value);
        }

        private static void SerializeAgentVisual(
            ICollection<string> lines,
            string prefix,
            CoopCampaignMapPrototypeAgentVisualState visual)
        {
            lines.Add(prefix + "Present=" + (visual != null));
            if (visual == null)
                return;

            lines.Add(prefix + "BodyProperties=" + EncodeText(visual.BodyProperties));
            lines.Add(prefix + "IsFemale=" + visual.IsFemale);
            lines.Add(prefix + "Race=" + visual.Race.ToString(CultureInfo.InvariantCulture));
            lines.Add(prefix + "SkeletonType=" + visual.SkeletonType.ToString(CultureInfo.InvariantCulture));
            lines.Add(prefix + "RightWieldedItemIndex=" + visual.RightWieldedItemIndex.ToString(CultureInfo.InvariantCulture));
            lines.Add(prefix + "LeftWieldedItemIndex=" + visual.LeftWieldedItemIndex.ToString(CultureInfo.InvariantCulture));
            lines.Add(prefix + "MountCreationKey=" + EncodeText(visual.MountCreationKey));
            lines.Add(prefix + "HasBanner=" + visual.HasBanner);
            lines.Add(prefix + "AddColorRandomness=" + visual.AddColorRandomness);
            string[] itemIds = visual.EquipmentItemIds ?? Array.Empty<string>();
            for (int slot = 0;
                 slot < CoopCampaignMapPrototypeContract.EquipmentSlotCount;
                 slot++)
            {
                lines.Add(
                    prefix + "EquipmentItem." +
                    slot.ToString(CultureInfo.InvariantCulture) + "=" +
                    EncodeText(slot < itemIds.Length ? itemIds[slot] : string.Empty));
            }
        }

        private static bool TryParseAgentVisual(
            IReadOnlyDictionary<string, string> values,
            string prefix,
            out CoopCampaignMapPrototypeAgentVisualState visual)
        {
            visual = null;
            if (!TryReadBool(values, prefix + "Present", out bool present))
                return false;
            if (!present)
                return true;

            if (!values.TryGetValue(prefix + "BodyProperties", out string encodedBodyProperties) ||
                !TryDecodeText(encodedBodyProperties, out string bodyProperties) ||
                !TryReadBool(values, prefix + "IsFemale", out bool isFemale) ||
                !TryReadInt(values, prefix + "Race", out int race) ||
                !TryReadInt(values, prefix + "SkeletonType", out int skeletonType) ||
                !TryReadInt(values, prefix + "RightWieldedItemIndex", out int rightWieldedItemIndex) ||
                !TryReadInt(values, prefix + "LeftWieldedItemIndex", out int leftWieldedItemIndex) ||
                !values.TryGetValue(prefix + "MountCreationKey", out string encodedMountCreationKey) ||
                !TryDecodeText(encodedMountCreationKey, out string mountCreationKey) ||
                !TryReadBool(values, prefix + "HasBanner", out bool hasBanner) ||
                !TryReadBool(values, prefix + "AddColorRandomness", out bool addColorRandomness))
            {
                return false;
            }

            var itemIds = new string[
                CoopCampaignMapPrototypeContract.EquipmentSlotCount];
            for (int slot = 0; slot < itemIds.Length; slot++)
            {
                string key = prefix + "EquipmentItem." +
                             slot.ToString(CultureInfo.InvariantCulture);
                if (!values.TryGetValue(key, out string encodedItemId) ||
                    !TryDecodeText(encodedItemId, out itemIds[slot]))
                {
                    return false;
                }
            }

            visual = new CoopCampaignMapPrototypeAgentVisualState
            {
                BodyProperties = bodyProperties,
                IsFemale = isFemale,
                Race = race,
                SkeletonType = skeletonType,
                RightWieldedItemIndex = rightWieldedItemIndex,
                LeftWieldedItemIndex = leftWieldedItemIndex,
                MountCreationKey = mountCreationKey,
                HasBanner = hasBanner,
                AddColorRandomness = addColorRandomness,
                EquipmentItemIds = itemIds
            };
            return CoopCampaignMapPrototypeContract.IsValidAgentVisualState(
                visual,
                requireBodyProperties: bodyProperties.Length != 0);
        }

        private static bool TryReadBool(
            IReadOnlyDictionary<string, string> values,
            string key,
            out bool value)
        {
            value = false;
            return values.TryGetValue(key, out string rawValue) &&
                   bool.TryParse(rawValue, out value);
        }

        private static bool TryReadUInt(
            IReadOnlyDictionary<string, string> values,
            string key,
            out uint value)
        {
            value = 0u;
            return values.TryGetValue(key, out string rawValue) &&
                   uint.TryParse(
                       rawValue,
                       NumberStyles.Integer,
                       CultureInfo.InvariantCulture,
                       out value);
        }

        private static string EncodeText(string value)
        {
            return Convert.ToBase64String(
                Encoding.UTF8.GetBytes(value ?? string.Empty));
        }

        private static bool TryDecodeText(string value, out string decoded)
        {
            decoded = null;
            try
            {
                decoded = Encoding.UTF8.GetString(
                    Convert.FromBase64String(value ?? string.Empty));
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryReadDateTime(
            IReadOnlyDictionary<string, string> values,
            string key,
            out DateTime value)
        {
            value = DateTime.MinValue;
            return values.TryGetValue(key, out string rawValue) &&
                   DateTime.TryParse(
                       rawValue,
                       CultureInfo.InvariantCulture,
                       DateTimeStyles.RoundtripKind,
                       out value);
        }

        private static bool Fail(string reasonValue, out string reason)
        {
            reason = reasonValue;
            return false;
        }
    }
}
