// Exact original metadata records, independently decoded including every submesh and tail.
// Game 1.5.8 moved 20 of the 21 between the shared packages; their bytes did not change.
namespace CoopSpectator.DedicatedHelper
{
    internal sealed partial class CoopNavalOarGeometry
    {
        private static readonly Record[] Records = new[]
        {
            new Record("shipyards.tpac", "base_oar_4m", 1024, "FA4A36B547B6A0746E572D2BE05F3BC28E20DB67CF34AD8ADAE7784202E7B296", 228, 545, 862),
            new Record("meshes_shared_4.tpac", "base_oar_6m", 1024, "721A6E18DB47CD7824685FF10CB5D50787B311CF220F98EFAAF035975D225CB1", 228, 545, 862),
            new Record("meshes_shared_1.tpac", "base_oar_8m", 1024, "E4B762D13FB660687B26E5CE831EED168CB66C6C2BFE1FF9AA7890F2DFAC1570", 228, 545, 862),
            new Record("meshes_shared_8.tpac", "narrow_oar_l1_4m", 1039, "7EF9C2FE9625127003FD50077455D71273540785D39B4EE02DA0E4060B903C04", 233, 555, 877),
            new Record("meshes_shared_5.tpac", "narrow_oar_l1_6m", 1039, "69BC1D9FECDF84CFA85B6D9AB66B96A6ED90EF2CC975CBF17092F3E491AD3254", 233, 555, 877),
            new Record("meshes_shared_8.tpac", "narrow_oar_l1_8m", 1039, "7CDAAC4C33A6EC56D9F06F5DA8E8D54A511E600E3D059D6FEF3A7A71A2C74401", 233, 555, 877),
            new Record("meshes_shared_2.tpac", "narrow_oar_l2_4m", 1949, "89570BAADE91A4A7C77B329B68F9F5E834D64C0F0CE2848FB6296D90E9B4E6C1", 235, 554, 857, 1181, 1484, 1808),
            new Record("meshes_shared_3.tpac", "narrow_oar_l2_6m", 1949, "282FD9C283245E7397FC9A89F8B27EAFFE06901F92F1ABCF6F5A1C4A26F3D370", 235, 554, 857, 1181, 1484, 1808),
            new Record("meshes_shared_9.tpac", "narrow_oar_l2_8m", 1949, "78F8F27910B81E49197FDAD0FFE89B2C5EF93D659686B61C8427ECCB7A8316C4", 235, 554, 857, 1181, 1484, 1808),
            new Record("meshes_shared_0.tpac", "narrow_oar_l3_4m", 3454, "35D55A7B94D82C2979E86C565786AC2848BD3E67455E19380D8DD85B78845824", 235, 533, 852, 1150, 1453, 1756, 2080, 2383, 2686, 2989, 3313),
            new Record("meshes_shared_2.tpac", "narrow_oar_l3_6m", 3454, "39FB113A5B527E2A09967FDA703620428140C35AE4000CCE9293AA95BE3D7D73", 235, 533, 852, 1150, 1453, 1756, 2080, 2383, 2686, 2989, 3313),
            new Record("meshes_shared_9.tpac", "narrow_oar_l3_8m", 3454, "50F485B75A0F0ED0EC9A95105A1655B73FDB96CC18CA38006C335E66B45AEA0C", 235, 533, 852, 1150, 1453, 1756, 2080, 2383, 2686, 2989, 3313),
            new Record("meshes_shared_7.tpac", "wide_oar_l1_4m", 1033, "B0C0D61E5179E5837DF356688719226A401886BAE46B08926222E9DA87436F31", 231, 551, 871),
            new Record("meshes_shared_5.tpac", "wide_oar_l1_6m", 1033, "6BBC92612762017F5692B5E2A3002C7E53AE8F973ED06280853A264C8C3F3917", 231, 551, 871),
            new Record("meshes_shared_7.tpac", "wide_oar_l1_8m", 1033, "4C552D0417478107C877A5A516FF5A6E332F560F06BF879C9A4DF4B4A78D778B", 231, 551, 871),
            new Record("meshes_shared_1.tpac", "wide_oar_l2_4m", 2000, "65CD19A62866D64D9778C7B71A43152A27ECBE773BD8EE35DCCFA76387887808", 233, 550, 872, 1194, 1516, 1838),
            new Record("meshes_shared_6.tpac", "wide_oar_l2_6m", 2000, "40FBD52851E3FE979A556041CA6B83BDEF8A7E392ECED475A7B0F69DDC87773A", 233, 550, 872, 1194, 1516, 1838),
            new Record("meshes_shared_4.tpac", "wide_oar_l2_8m", 2000, "C4D104B4FD4E37111DB9F82E40BEEB63158C6D4EB029E9394AA671EFE848C303", 233, 550, 872, 1194, 1516, 1838),
            new Record("meshes_shared_6.tpac", "wide_oar_l3_4m", 3495, "13C8F50FA75A1AF00B9DF15CCBE684C992A36E550EFF08071DFAEC2F74260223", 233, 550, 867, 1163, 1464, 1786, 2108, 2409, 2710, 3032, 3354),
            new Record("meshes_shared_0.tpac", "wide_oar_l3_6m", 3495, "7A9973E72E4410A054CBB4562D22183ABA36BC71F3A46F841A849CB43477425B", 233, 550, 867, 1163, 1464, 1786, 2108, 2409, 2710, 3032, 3354),
            new Record("meshes_shared_3.tpac", "wide_oar_l3_8m", 3495, "6C696FD5B470185C7967DF64EC7C8DF3A66B8121628D236918DBF796AEE2C29B", 233, 550, 867, 1163, 1464, 1786, 2108, 2409, 2710, 3032, 3354),
        };
    }
}
