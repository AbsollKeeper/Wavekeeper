using UnityEngine;

namespace Wavekeeper
{
    // A picture of our board for the hammer (and the wave rush icon), instead of the raft's: a copy of the model is
    // photographed once by a hidden camera, on a layer nothing else uses, with its own light.
    internal static class BoardIcon
    {
        private const int Size = 256;

        internal static Sprite Make(Transform model)
        {
            if (model == null) return null;
            int layer = FreeLayer();
            if (layer < 0) { Plugin.Log.LogWarning("[icon] no free layer: the board keeps the raft's icon"); return null; }
            GameObject copy = null, camGo = null, lightGo = null;
            RenderTexture rt = null;
            Color ambient = RenderSettings.ambientLight;
            UnityEngine.Rendering.AmbientMode mode = RenderSettings.ambientMode;
            bool fog = RenderSettings.fog;
            try
            {
                copy = Object.Instantiate(model.gameObject);
                copy.SetActive(true);
                copy.transform.SetPositionAndRotation(new Vector3(0f, 6000f, 0f), Quaternion.identity);
                foreach (Transform t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                Bounds b = new Bounds(copy.transform.position, Vector3.zero);
                bool any = false;
                foreach (Renderer r in copy.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                if (!any) return null;

                camGo = new GameObject("wk_iconcam");
                Camera cam = camGo.AddComponent<Camera>();
                cam.enabled = false;
                cam.cullingMask = 1 << layer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.fieldOfView = 30f;
                cam.allowHDR = false; cam.allowMSAA = false;
                // from the front-left and a little above, so the sail and the board both show
                Vector3 dir = new Vector3(-1f, 0.55f, 0.8f).normalized;
                float radius = b.extents.magnitude;
                float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.95f;
                cam.transform.position = b.center + dir * dist;
                cam.transform.LookAt(b.center);
                cam.nearClipPlane = 0.05f; cam.farClipPlane = dist + radius * 2f;

                lightGo = new GameObject("wk_iconlight");
                Light l = lightGo.AddComponent<Light>();
                l.type = LightType.Directional;
                l.cullingMask = 1 << layer;
                l.intensity = 1.3f;
                l.color = new Color(1f, 0.97f, 0.9f);
                l.transform.rotation = Quaternion.LookRotation(-(dir + new Vector3(0.6f, 0.8f, 0f)).normalized);

                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
                RenderSettings.fog = false;

                rt = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(Size, Size, TextureFormat.ARGB32, false) { name = "wk_board_icon" };
                tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                cam.targetTexture = null;
                Plugin.Debug("[icon] board photographed on layer " + layer + ", size " + b.size.ToString("0.0"));
                return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[icon] could not photograph the board: " + e.Message); return null; }
            finally
            {
                RenderSettings.ambientLight = ambient; RenderSettings.ambientMode = mode; RenderSettings.fog = fog;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (copy != null) Object.DestroyImmediate(copy);
                if (camGo != null) Object.DestroyImmediate(camGo);
                if (lightGo != null) Object.DestroyImmediate(lightGo);
            }
        }

        private static int FreeLayer()
        {
            for (int i = 31; i >= 20; i--) if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) return i;
            return -1;
        }
    }
}
