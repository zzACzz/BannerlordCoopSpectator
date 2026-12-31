using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using CoopSpectator.Infrastructure;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace CoopSpectator.Campaign
{
    // Host-only. Tells which facial animation the stock conversation gave an
    // actor, without touching the actor: a skeleton has no getter for it.
    // Stock source (installed ConversationManager.ProcessSentence): the tags of
    // the current line, MBTextManager.GetConversationAnimations -> [1] idle
    // face, [3] reaction face, applied to the speaker on the middle channel;
    // a reaction plays once, an idle face loops. Before the first tagged line
    // an actor wears CharacterHelper.GetDefaultFaceIdle. Voice and lip
    // movement are not part of this.
    internal static class CoopCampaignMapConversationFaceCapture
    {
        private sealed class Face
        {
            public string Name = string.Empty;
            public bool Loop;
            public byte Revision;
            public TextObject Line;
        }

        private static readonly FieldInfo SentenceText = typeof(ConversationManager).GetField(
            "_currentSentenceText", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly ConditionalWeakTable<object, Face> Faces = new ConditionalWeakTable<object, Face>();
        private static TextObject _parsedLine;
        private static string _parsedName = string.Empty;
        private static bool _parsedLoop;
        private static bool _missingReported;

        // The line being spoken, or null. Read once per capture.
        internal static TextObject CurrentLine(ConversationManager manager)
        {
            if (manager == null) return null;
            if (SentenceText == null)
            {
                if (!_missingReported)
                {
                    _missingReported = true;
                    ModLogger.Info("CoopCampaignMapConversationFaceCapture: the game no longer has " +
                        "ConversationManager._currentSentenceText; guests will see no facial expressions.");
                }
                return null;
            }
            return SentenceText.GetValue(manager) as TextObject;
        }

        // actor: the Agent or AgentVisuals that owns the face (identity only).
        // wearsDefault: stock gave this actor a default idle face at the start.
        // speaks: this actor is the one the current line animates.
        internal static void Fill(CoopCampaignMapConversationActorPose pose, object actor,
            BasicCharacterObject character, bool wearsDefault, bool speaks, TextObject line)
        {
            if (pose == null || actor == null) return;
            Face face = Faces.GetValue(actor, _ => First(character, wearsDefault));
            if (speaks && line != null && !ReferenceEquals(face.Line, line))
            {
                face.Line = line;
                Parse(line);
                if (_parsedName.Length != 0)
                {
                    face.Name = _parsedName;
                    face.Loop = _parsedLoop;
                    face.Revision = unchecked((byte)(face.Revision + 1));
                }
            }
            pose.FaceAnimation = face.Name;
            pose.FaceLoop = face.Loop;
            pose.FaceRevision = face.Revision;
        }

        private static Face First(BasicCharacterObject character, bool wearsDefault)
        {
            var face = new Face();
            if (!wearsDefault || !(character is CharacterObject campaignCharacter)) return face;
            try
            {
                string name = CharacterHelper.GetDefaultFaceIdle(campaignCharacter);
                if (!string.IsNullOrEmpty(name) && CoopCampaignMapConversationPoseCodec.IsFace(name))
                {
                    face.Name = name;
                    face.Loop = true;
                    face.Revision = 1;
                }
            }
            catch (Exception) { }
            return face;
        }

        // Parsing copies and renders the text; do it once per line, not per tick.
        private static void Parse(TextObject line)
        {
            if (ReferenceEquals(_parsedLine, line)) return;
            _parsedLine = line;
            _parsedName = string.Empty;
            _parsedLoop = false;
            try
            {
                string[] animations = MBTextManager.GetConversationAnimations(line);
                if (animations == null || animations.Length < 4) return;
                if (!string.IsNullOrEmpty(animations[3])) { _parsedName = animations[3]; _parsedLoop = false; }
                else if (!string.IsNullOrEmpty(animations[1])) { _parsedName = animations[1]; _parsedLoop = true; }
                if (!CoopCampaignMapConversationPoseCodec.IsFace(_parsedName)) _parsedName = string.Empty;
            }
            catch (Exception) { _parsedName = string.Empty; }
        }
    }
}
