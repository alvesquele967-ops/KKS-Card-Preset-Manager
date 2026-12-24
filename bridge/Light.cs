using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using BepInEx;
using UnityEngine;

[BepInPlugin("kks.cardmanager.light", "KKS Card Manager Light", "1.0.0")]
[BepInProcess("CharaStudio")]
public sealed class KKSCharLightBridge : BaseUnityPlugin
{
    private string CommandPath { get { return Path.Combine(Path.GetDirectoryName(Info.Location), "chara_light_command.txt"); } }
    private string StatusPath { get { return Path.Combine(Path.GetDirectoryName(Info.Location), "chara_light_status.txt"); } }
    private string LayerPath { get { return Path.Combine(Path.GetDirectoryName(Info.Location), "chara_point_layer_command.txt"); } }
    private string LayerStatusPath { get { return Path.Combine(Path.GetDirectoryName(Info.Location), "chara_point_layer_status.txt"); } }
    private DateTime lastWrite;
    private DateTime lastLayerWrite;
    private float nextCheck;

    private void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.4f;
        ApplyLayerCommand();
        try
        {
            if (!File.Exists(CommandPath)) return;
            DateTime stamp = File.GetLastWriteTimeUtc(CommandPath);
            if (stamp == lastWrite) return;
            lastWrite = stamp;
            string[] values = File.ReadAllText(CommandPath).Trim().Split(',');
            if (values.Length != 6) throw new FormatException("Expected intensity,rotationX,rotationY,red,green,blue");
            float[] v = new float[6];
            for (int i = 0; i < 6; i++) v[i] = float.Parse(values[i], CultureInfo.InvariantCulture);
            if (v[0] < 0 || v[0] > 8) throw new ArgumentOutOfRangeException("intensity");
            for (int i = 3; i < 6; i++) if (v[i] < 0 || v[i] > 1) throw new ArgumentOutOfRangeException("color");

            Studio.Studio studio = Singleton<Studio.Studio>.Instance;
            if (studio == null || studio.cameraLightCtrl == null) throw new InvalidOperationException("Studio character light unavailable");
            Studio.CameraLightCtrl.LightInfo info = studio.sceneInfo.charaLight;
            info.intensity = v[0];
            info.rot[0] = v[1];
            info.rot[1] = v[2];
            info.color = new Color(v[3], v[4], v[5], 1f);
            FieldInfo field = typeof(Studio.CameraLightCtrl).GetField("lightChara", BindingFlags.Instance | BindingFlags.NonPublic);
            object calc = field.GetValue(studio.cameraLightCtrl);
            MethodInfo reflect = calc.GetType().GetMethod("Reflect", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo updateUi = calc.GetType().GetMethod("UpdateUI", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            reflect.Invoke(calc, null);
            updateUi.Invoke(calc, null);
            File.WriteAllText(StatusPath, "OK " + DateTime.UtcNow.ToString("o") + " " + File.ReadAllText(CommandPath));
        }
        catch (Exception ex)
        {
            File.WriteAllText(StatusPath, "ERROR " + ex);
            Logger.LogError(ex);
        }
    }

    private void ApplyLayerCommand()
    {
        try
        {
            if (!File.Exists(LayerPath)) return;
            DateTime stamp = File.GetLastWriteTimeUtc(LayerPath);
            if (stamp == lastLayerWrite) return;
            lastLayerWrite = stamp;
            int id = int.Parse(File.ReadAllText(LayerPath).Trim(), CultureInfo.InvariantCulture);
            Studio.Studio studio = Singleton<Studio.Studio>.Instance;
            Studio.OCILight item = studio.dicObjectCtrl[id] as Studio.OCILight;
            if (item == null || item.light == null) throw new InvalidOperationException("Light id unavailable: " + id);
            int oldMask = item.light.cullingMask;
            foreach (Transform child in item.objectLight.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = 10;
            item.light.cullingMask = oldMask | (1 << 10);
            item.light.renderMode = LightRenderMode.ForcePixel;
            File.WriteAllText(LayerStatusPath, "OK id=" + id + " oldMask=" + oldMask + " newMask=" + item.light.cullingMask);
        }
        catch (Exception ex)
        {
            File.WriteAllText(LayerStatusPath, "ERROR " + ex);
            Logger.LogError(ex);
        }
    }
}
