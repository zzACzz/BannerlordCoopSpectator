using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Infrastructure;

internal static class BarterPresentationTests
{
    private static void Check(bool condition, string label) { if (!condition) throw new Exception("Barter: " + label); }
    private static CoopCampaignPresentationValue Flag(bool value) => new CoopCampaignPresentationValue { Kind = CoopCampaignPresentationValueKind.Boolean, Number = value ? 1 : 0 };
    private static CoopCampaignPresentationValue Number(int value) => new CoopCampaignPresentationValue { Kind = CoopCampaignPresentationValueKind.Integer, Number = value };
    private static CoopCampaignPresentationValue Text(string value) => new CoopCampaignPresentationValue { Kind = CoopCampaignPresentationValueKind.Text, Text = value };
    private static CoopCampaignPresentationValue List(params CoopCampaignPresentationValue[] items) =>
        new CoopCampaignPresentationValue { Kind = CoopCampaignPresentationValueKind.List, Items = new List<CoopCampaignPresentationValue>(items) };
    private static CoopCampaignPresentationValue Item(string label, int offered)
    {
        var item = CoopCampaignPresentationValue.Node();
        item.Properties["ItemLbl"] = Text(label); item.Properties["CurrentOfferedAmount"] = Number(offered);
        item.Properties["IsOffered"] = Flag(offered > 0); item.Properties["BarterableType"] = Text("peace_barterable");
        return item;
    }
    private static CoopCampaignBarterPresentation Fixture()
    {
        var root = CoopCampaignPresentationValue.Node();
        root.Properties["LeftNameLbl"] = Text("Derthert"); root.Properties["RightNameLbl"] = Text("Хост");
        root.Properties["LeftOfferList"] = List(Item("Мир", 1)); root.Properties["RightOfferList"] = List();
        root.Properties["LeftDiplomaticList"] = List(Item("Мир", 1)); root.Properties["RightGoldList"] = List(Item("Gold", 0));
        root.Properties["IsOfferDisabled"] = Flag(true); root.Properties["ResultBarOffererPercentage"] = Number(40);
        root.Properties["ResultBarOtherPercentage"] = Number(100); root.Properties["OfferLbl"] = Text("Offer");
        return new CoopCampaignBarterPresentation { WindowId = Guid.NewGuid().ToString("N"), Root = root };
    }

    internal static void Run()
    {
        var state = Fixture();
        Check(CoopCampaignBarterCodec.TryEncode(state, out var bytes), "panel encodes");
        Check(state.IsValid() &&
            CoopCampaignBarterCodec.TryDecode(bytes, out var decoded) && decoded.WindowId == state.WindowId &&
            decoded.Root.Properties["LeftOfferList"].Items[0].Properties["ItemLbl"].Text == "Мир" &&
            decoded.Root.Properties["RightNameLbl"].Text == "Хост" &&
            decoded.Root.Properties["ResultBarOffererPercentage"].Number == 40, "panel roundtrip");
        var clone = state.Clone();
        state.Root.Properties["ResultBarOffererPercentage"].Number = 95;
        Check(clone.Root.Properties["ResultBarOffererPercentage"].Number == 40, "deep snapshot");

        var menu = new CoopCampaignMapMenuPresentation { MenuId = "barter:" + state.WindowId, Barter = state };
        Check(menu.IsValid() && CoopCampaignMapMenuCodec.TrySerialize(3, menu, out var payload) &&
            CoopCampaignMapMenuCodec.TryDeserialize(payload, out long revision, out var restored) && revision == 3 &&
            restored.Barter != null && restored.Barter.WindowId == state.WindowId && restored.AutoBattle == null && restored.Aftermath == null &&
            restored.Barter.Root.Properties["ResultBarOffererPercentage"].Number == 95, "menu channel roundtrip");
        Check(menu.TrySnapshot(out var snapshot) && !ReferenceEquals(snapshot.Barter, state) && snapshot.Barter.WindowId == state.WindowId, "menu snapshot is detached");
        menu.MenuId = "barter:" + Guid.NewGuid().ToString("N"); Check(!menu.IsValid(), "menu id must name the window"); menu.MenuId = "barter:" + state.WindowId;
        menu.Options.Add(new CoopCampaignMapMenuOption { Text = "Leave" }); Check(!menu.IsValid(), "no campaign options under the panel"); menu.Options.Clear();
        menu.Aftermath = new CoopCampaignAftermathPresentation { Kind = CoopCampaignAftermathKind.Loot, WindowId = Guid.NewGuid().ToString("N"), Root = CoopCampaignPresentationValue.Node() };
        Check(!menu.IsValid(), "panel cannot overlap a loot screen"); menu.Aftermath = null;
        menu.Barter = null; menu.MenuId = "town";
        Check(CoopCampaignMapMenuCodec.TrySerialize(4, menu, out var closed) &&
            CoopCampaignMapMenuCodec.TryDeserialize(closed, out _, out var cleared) && cleared.Barter == null, "closing the panel revokes it");

        foreach (string key in new[] { "LeftOfferList", "RightOfferList", "LeftNameLbl", "RightNameLbl" })
        {
            var broken = Fixture(); broken.Root.Properties.Remove(key);
            Check(!broken.IsValid() && !CoopCampaignBarterCodec.TryEncode(broken, out _), "missing " + key + " is not a barter panel");
        }
        var wrongKind = Fixture(); wrongKind.Root.Properties["LeftOfferList"] = Text("x"); Check(!wrongKind.IsValid(), "offer list must be a list");
        Check(!new CoopCampaignBarterPresentation { WindowId = "not-a-guid", Root = Fixture().Root }.IsValid() &&
            !new CoopCampaignBarterPresentation { WindowId = Guid.Empty.ToString("N"), Root = Fixture().Root }.IsValid() &&
            !new CoopCampaignBarterPresentation { WindowId = Guid.NewGuid().ToString("N") }.IsValid(), "window id and root are required");
        foreach (int length in Enumerable.Range(0, bytes.Length))
            Check(!CoopCampaignBarterCodec.TryDecode(bytes.Take(length).ToArray(), out _), "truncated tree rejected");
        Check(!CoopCampaignBarterCodec.TryDecode(bytes.Concat(new byte[] { 0 }).ToArray(), out _), "trailing bytes rejected");
        // An auto-battle tree must not be accepted as a barter panel.
        var foreign = (byte[])bytes.Clone(); foreign[0] ^= 0x01;
        Check(!CoopCampaignBarterCodec.TryDecode(foreign, out _), "foreign magic rejected");
    }
}
