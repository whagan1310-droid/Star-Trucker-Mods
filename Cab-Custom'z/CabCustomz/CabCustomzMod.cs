using MelonLoader;
using UnityEngine;

namespace CabCustomz;

public class CabCustomzMod : MelonMod
{
    private bool _dumpedLiveTextures;
    private float _nextDumpTime;

    public override void OnInitializeMelon()
    {
        TheCapnStrip.Init();
        TruckLivery.Init();
        MasterReset.Init(MelonPreferences.GetCategory("CabCustomz"));
        LoggerInstance.Msg("Cab Custom'z 1.0.22 loaded. Star Strips and truck liveries are read from Mods\\CabCustomz\\strips.json and liveries.json.");
    }

    public override void OnUpdate()
    {
        TheCapnStrip.Tick();
        TruckLivery.Tick();
        DumpLiveTexturesOnce();
    }

    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        TheCapnStrip.InvalidateApply();
        TheCapnStrip.RequestApply();
        TruckLivery.InvalidateApply();
        TruckLivery.RequestApply();
        _dumpedLiveTextures = false;
        _nextDumpTime = Time.unscaledTime + 3f;
    }

    private void DumpLiveTexturesOnce()
    {
        if (_dumpedLiveTextures || Time.unscaledTime < _nextDumpTime)
            return;
        if (!TheCapnStrip.InSavePublic())
            return;

        try
        {
            var textures = Resources.FindObjectsOfTypeAll<Texture2D>();
            if (textures == null)
                return;

            int winds = 0;
            int liveries = 0;
            for (int i = 0; i < textures.Length; i++)
            {
                var tex = textures[i];
                if (tex == null || string.IsNullOrEmpty(tex.name))
                    continue;
                bool isWind = tex.name.IndexOf("WindscreenDecal", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool isLiv = tex.name.IndexOf("Livery", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                             tex.name.IndexOf("Trailer", System.StringComparison.OrdinalIgnoreCase) < 0;
                if (!isWind && !isLiv)
                    continue;
                LoggerInstance.Msg("LIVE TEX " + tex.name + " " + tex.width + "x" + tex.height);
                if (isWind) winds++;
                if (isLiv) liveries++;
            }

            LoggerInstance.Msg("LIVE TEX dump complete. windscreen=" + winds + " truckLivery=" + liveries);
            _dumpedLiveTextures = true;
        }
        catch (System.Exception ex)
        {
            LoggerInstance.Warning("Live texture dump failed: " + ex.Message);
            _dumpedLiveTextures = true;
        }
    }
}
