// ---------------------------------------------------------------------------
// Derived from Advanced Vehicle Options (AVO).
//   Original work Copyright (C) SamsamTS and the AVO contributors.
//   AVO is licensed under the GNU General Public License version 2.
// This file was substantially modified by Ra6mt for
//   Realistic Vehicle Motion (RVM) during 2026 (versions 1.0.x - 1.2.0).
// RVM as a whole is distributed under the GNU GPL v2; see LICENSE.
// ---------------------------------------------------------------------------
using ColossalFramework;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// 3D vehicle preview renderer, ported from Advanced Vehicle Options
    /// (PreviewRenderer.cs). It temporarily borrows the game's sun light,
    /// draws the vehicle mesh with the game's own material into a
    /// RenderTexture, then restores every global light/info-mode setting.
    ///
    /// The resulting texture is assigned to a UITextureSprite in the vehicle
    /// tuning panel, so every vehicle gets a real 3D thumbnail just like AVO.
    /// </summary>
    public class VehiclePreviewRenderer : MonoBehaviour
    {
        private Camera m_camera;
        private float m_rotation = -60f;
        private float m_zoom = 3f;

        public VehiclePreviewRenderer()
        {
            m_camera = new GameObject("RVM_PreviewCamera").AddComponent<Camera>();
            m_camera.transform.SetParent(transform);
            // v1.0.11: opaque dark backdrop instead of fully transparent,
            // which let the light panel colour show through as a pale box.
            m_camera.backgroundColor = new Color(0.09f, 0.10f, 0.12f, 1f);
            m_camera.fieldOfView = 30f;
            m_camera.nearClipPlane = 1f;
            m_camera.farClipPlane = 1000f;
            m_camera.allowHDR = true;
            m_camera.enabled = false;
            m_camera.targetTexture = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32);
            m_camera.pixelRect = new Rect(0f, 0f, 512f, 512f);
            m_camera.clearFlags = CameraClearFlags.Color;
        }

        public Vector2 size
        {
            get
            {
                if (m_camera.targetTexture == null) return Vector2.zero;
                return new Vector2(m_camera.targetTexture.width, m_camera.targetTexture.height);
            }
            set
            {
                if (value.x < 32f || value.y < 32f) return;
                RenderTexture rt = new RenderTexture((int)value.x, (int)value.y, 24, RenderTextureFormat.ARGB32);
                m_camera.targetTexture = rt;
                m_camera.pixelRect = new Rect(0f, 0f, value.x, value.y);
            }
        }

        public RenderTexture texture { get { return m_camera == null ? null : m_camera.targetTexture; } }

        public float cameraRotation
        {
            get { return m_rotation; }
            set { m_rotation = value % 360f; }
        }

        public float zoom
        {
            get { return m_zoom; }
            set { m_zoom = Mathf.Clamp(value, 0.5f, 5f); }
        }

        // v1.0.0 (locate/smooth pass): drag and wheel events can fire far more
        // often than the display refreshes. Rendering inside every UI event
        // piled up expensive RenderTexture work, so the visible model lagged
        // behind the cursor and then caught up in a jump - the "acceleration"
        // feel. Queue the request instead and draw at most once per frame.
        private VehicleInfo m_pendingInfo;
        private Color m_pendingColor;
        private bool m_pendingUseColor;
        private bool m_renderQueued;

        public void QueueRender(VehicleInfo info, Color color, bool useColor)
        {
            m_pendingInfo = info;
            m_pendingColor = color;
            m_pendingUseColor = useColor;
            m_renderQueued = true;
        }

        private void Update()
        {
            if (!m_renderQueued) return;
            m_renderQueued = false;
            VehicleInfo info = m_pendingInfo;
            Color color = m_pendingColor;
            bool useColor = m_pendingUseColor;
            RenderVehicle(info, color, useColor);
        }

        public void RenderVehicle(VehicleInfo info)
        {
            RenderVehicle(info, info.m_color0, false);
        }

        public void RenderVehicle(VehicleInfo info, Color color, bool useColor)
        {
            if (info == null || info.m_mesh == null || info.m_material == null || m_camera == null) return;

            InfoManager infoManager = Singleton<InfoManager>.instance;
            InfoManager.InfoMode currentMode = infoManager.CurrentMode;
            InfoManager.SubInfoMode currentSub = infoManager.CurrentSubMode;
            infoManager.SetCurrentMode(InfoManager.InfoMode.None, InfoManager.SubInfoMode.Default);
            infoManager.UpdateInfoMode();

            Light sun = DayNightProperties.instance.sunLightSource;
            float intensity = sun.intensity;
            Color lightColor = sun.color;
            Vector3 angles = sun.transform.eulerAngles;
            sun.intensity = 2f;
            sun.color = Color.white;
            sun.transform.eulerAngles = new Vector3(50f, 180f, 70f);

            Light main = RenderManager.instance.MainLight;
            RenderManager.instance.MainLight = sun;
            if (main == DayNightProperties.instance.moonLightSource)
            {
                DayNightProperties.instance.sunLightSource.enabled = true;
                DayNightProperties.instance.moonLightSource.enabled = false;
            }

            Bounds bounds = info.m_mesh.bounds;
            float magnitude = bounds.extents.magnitude;
            float pad = magnitude + 16f;
            float dist = magnitude * m_zoom;
            m_camera.transform.position = Vector3.forward * dist;
            m_camera.transform.rotation = Quaternion.AngleAxis(180f, Vector3.up);
            m_camera.nearClipPlane = Mathf.Max(dist - pad * 1.5f, 0.01f);
            m_camera.farClipPlane = dist + pad * 1.5f;

            Quaternion rotation = Quaternion.Euler(20f, 0f, 0f) * Quaternion.Euler(0f, m_rotation, 0f);
            Vector3 position = rotation * -bounds.center;
            Vector3 one = Vector3.one;
            Matrix4x4 body = Matrix4x4.TRS(position, rotation, one);
            Matrix4x4 tyre = info.m_vehicleAI.CalculateTyreMatrix(
                Vehicle.Flags.Created, ref position, ref rotation, ref one, ref body);

            VehicleManager vm = Singleton<VehicleManager>.instance;
            MaterialPropertyBlock block = vm.m_materialBlock;
            block.Clear();
            block.SetMatrix(vm.ID_TyreMatrix, tyre);
            block.SetVector(vm.ID_TyrePosition, Vector3.zero);
            block.SetVector(vm.ID_LightState, Vector3.zero);
            if (useColor) block.SetColor(vm.ID_Color, color);
            vm.m_drawCallData.m_defaultCalls = vm.m_drawCallData.m_defaultCalls + 1;
            info.m_material.SetVectorArray(vm.ID_TyreLocation, info.m_generatedInfo.m_tyres);
            Graphics.DrawMesh(info.m_mesh, body, info.m_material, 0, m_camera, 0, block, true, true);
            m_camera.RenderWithShader(info.m_material.shader, string.Empty);

            sun.intensity = intensity;
            sun.color = lightColor;
            sun.transform.eulerAngles = angles;
            RenderManager.instance.MainLight = main;
            if (main == DayNightProperties.instance.moonLightSource)
            {
                DayNightProperties.instance.sunLightSource.enabled = false;
                DayNightProperties.instance.moonLightSource.enabled = true;
            }
            infoManager.SetCurrentMode(currentMode, currentSub);
            infoManager.UpdateInfoMode();
        }
    }
}
