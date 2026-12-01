// ---------------------------------------------------------------------------
// Derived from Advanced Vehicle Options (AVO).
//   Original work Copyright (C) SamsamTS and the AVO contributors.
//   AVO is licensed under the GNU General Public License version 2.
// This file was substantially modified by Ra6mt for
//   Realistic Vehicle Motion (RVM) during 2026 (versions 1.0.x - 1.2.0).
// RVM as a whole is distributed under the GNU GPL v2; see LICENSE.
// ---------------------------------------------------------------------------
using UnityEngine;
using ColossalFramework.UI;

namespace SmoothTurn
{
    /// <summary>
    /// One row in the vehicle list. Ported from Advanced Vehicle Options'
    /// UIVehicleItem.cs so the list looks and behaves like AVO:
    ///   - a category icon (game's own Ingame atlas sprites)
    ///   - the readable vehicle name (Locale VEHICLE_TITLE / workshop name)
    ///   - a "disabled" cross + greyed text when disabled
    ///   - a Steam Workshop badge for custom assets with a Steam ID
    ///   - alternating row background + highlighted selection
    ///
    /// IMPORTANT: unlike AVO, all controls are created lazily inside
    /// EnsureControls() from BOTH Start() and Display(). UIFastList calls
    /// Display() synchronously from DisplayAt() during panel build, before
    /// Unity has run this component's Start(); constructing controls only in
    /// Start() would leave every row blank. Lazy init makes it order-proof.
    /// </summary>
    public class VehicleRow : UIPanel, IUIFastListRow
    {
        private UISprite m_icon;
        private UISprite m_disabled;
        private UILabel m_name;
        private UIPanel m_background;
        private UISprite m_steamIcon;
        private VehicleOption m_options;

        public VehicleOption options
        {
            get { return m_options; }
            set { m_options = value; }
        }

        public UIPanel background
        {
            get
            {
                EnsureControls();
                // Ported from AVO UIVehicleItem.background: the panel is
                // created HERE, lazily. Without this the property returned
                // null and every Display() threw a NullReferenceException,
                // which aborted UIFastList.DisplayAt and left the list blank.
                if (m_background == null)
                {
                    m_background = AddUIComponent<UIPanel>();
                    m_background.width = width;
                    m_background.height = 40f;
                    m_background.relativePosition = Vector2.zero;
                    m_background.zOrder = 0;
                    m_background.isInteractive = false;
                }
                return m_background;
            }
        }

        public override void Start()
        {
            base.Start();
            EnsureControls();
        }

        private void EnsureControls()
        {
            isVisible = true;
            canFocus = true;
            isInteractive = true;
            width = parent == null ? 300f : parent.width;
            height = 40f;

            if (m_icon == null)
                m_icon = AddUIComponent<UISprite>();

            if (m_disabled == null)
            {
                m_disabled = AddUIComponent<UISprite>();
                m_disabled.atlas = UIUtils.GetAtlas("Ingame");
                m_disabled.spriteName = "Niet";
                // AVO's UIVehicleItem: size to the sprite's pixels then scale
                // down to 32x32 so the "no entry" sign matches the row icon
                // instead of covering the whole row.
                if (m_disabled.spriteInfo != null)
                    m_disabled.size = m_disabled.spriteInfo.pixelSize;
                UIUtils.ResizeIcon(m_disabled, new Vector2(32f, 32f));
                m_disabled.isVisible = false;
            }

            if (m_name == null)
            {
                m_name = AddUIComponent<UILabel>();
                m_name.textScale = 0.8f;
                m_name.textColor = GlassStyle.Text;
            }

            if (m_steamIcon == null)
            {
                m_steamIcon = AddUIComponent<UISprite>();
                m_steamIcon.atlas = UIUtils.GetAtlas("Ingame");
                m_steamIcon.spriteName = "SteamWorkshop";
                // Give it a known size so we can reserve a fixed gutter for
                // UIFastList's right-hand scrollbar (20px) when positioning.
                if (m_steamIcon.spriteInfo != null)
                    m_steamIcon.size = m_steamIcon.spriteInfo.pixelSize;
                UIUtils.ResizeIcon(m_steamIcon, new Vector2(28f, 28f));
                m_steamIcon.isVisible = false;
            }
        }

        public void Display(object data, bool isRowOdd)
        {
            EnsureControls();
            m_options = data as VehicleOption;
            if (m_options == null) return;

            // icon (guard atlas/sprite so a missing sprite can't blank the row)
            try
            {
                m_icon.atlas = UIUtils.GetAtlas("Ingame");
                m_icon.spriteName = CategorySprite.Get(m_options.category);
                if (m_icon.spriteInfo != null)
                {
                    m_icon.size = m_icon.spriteInfo.pixelSize;
                    UIUtils.ResizeIcon(m_icon, new Vector2(32f, 32f));
                }
                m_icon.relativePosition = new Vector3(10f, Mathf.Floor((height - m_icon.height) / 2f));
            }
            catch { m_icon.isVisible = false; }

            m_name.relativePosition = new Vector3(55f, 12f);
            m_name.text = m_options.displayName;
            m_disabled.isVisible = !m_options.enabled;
            m_disabled.relativePosition = new Vector3(10f, Mathf.Floor((height - m_disabled.height) / 2f));
            m_name.textColor = m_options.enabled ? GlassStyle.Text : new Color32(128, 128, 128, 255);

            string sid = m_options.steamID;
            m_steamIcon.isVisible = !string.IsNullOrEmpty(sid);
            m_steamIcon.tooltip = sid;
            // The list scrollbar is 20px wide and hugs the right edge. Keep a
            // 24px gutter (bar + small margin) so the badge is never clipped.
            float badgeW = m_steamIcon.width > 0f ? m_steamIcon.width : 28f;
            m_steamIcon.relativePosition = new Vector3(width - 24f - badgeW,
                Mathf.Floor((height - m_steamIcon.height) * 0.5f));

            if (isRowOdd)
            {
                background.backgroundSprite = "UnlockingItemBackground";
                background.color = new Color32(0, 0, 0, 128);
            }
            else
            {
                background.backgroundSprite = null;
            }
        }

        public void Select(bool isRowOdd)
        {
            EnsureControls();
            if (m_options == null) return;
            m_name.textColor = GlassStyle.Text;
            background.backgroundSprite = "ListItemHighlight";
            background.color = new Color32(255, 255, 255, 255);
        }

        public void Deselect(bool isRowOdd)
        {
            EnsureControls();
            if (m_options == null) return;
            m_name.textColor = m_options.enabled ? GlassStyle.Text : new Color32(128, 128, 128, 255);
            if (isRowOdd)
            {
                background.backgroundSprite = "UnlockingItemBackground";
                background.color = new Color32(0, 0, 0, 128);
            }
            else
            {
                background.backgroundSprite = null;
            }
        }
    }

    /// <summary>
    /// Maps our VCategory to the exact same game sprite names AVO uses in
    /// UIMainPanel.vehicleIconList, so every category gets a real icon.
    /// </summary>
    public static class CategorySprite
    {
        public static string Get(VCategory c)
        {
            switch (c)
            {
                case VCategory.Citizen: return "IconCitizenVehicle";
                case VCategory.Bicycle: return "IconCitizenBicycleVehicle";
                case VCategory.RaceDayBicycles: return "IconCitizenBicycleVehicle";
                case VCategory.Forestry: return "IconPolicyForest";
                case VCategory.Farming: return "IconPolicyFarming";
                case VCategory.Ore: return "IconPolicyOre";
                case VCategory.Oil: return "IconPolicyOil";
                case VCategory.Fishing: return "SubBarIndustryFishing";
                case VCategory.IndustryGeneric: return "SubBarIndustryUniqueFactory";
                case VCategory.IndustryPlayer: return "SubBarIndustryUniqueFactory";
                case VCategory.Police: return "ToolbarIconPolice";
                case VCategory.Prison: return "IconPolicyDoubleSentences";
                case VCategory.FireSafety: return "InfoIconFireSafety";
                case VCategory.Disaster: return "ToolbarIconFireDepartmentHovered";
                case VCategory.Healthcare: return "ToolbarIconHealthcare";
                case VCategory.Deathcare: return "IconPolicyNone";
                case VCategory.Garbage: return "InfoIconGarbage";
                case VCategory.WasteTransfer: return "InfoIconGarbage";
                case VCategory.Maintenance: return "InfoIconMaintenance";
                case VCategory.PostalService: return "SubBarPublicTransportPost";
                case VCategory.BankService: return "SubBarPublicTransportPost";
                case VCategory.TransportBus: return "SubBarPublicTransportBus";
                case VCategory.TransportIntercityBus: return "SubBarPublicTransportBus";
                case VCategory.TransportTrolleyBus: return "SubBarPublicTransportTrolleybus";
                case VCategory.TransportTaxi: return "SubBarPublicTransportTaxi";
                case VCategory.TransportMetro: return "SubBarPublicTransportMetro";
                case VCategory.TransportTram: return "SubBarPublicTransportTram";
                case VCategory.TransportMonorail: return "SubBarPublicTransportMonorail";
                case VCategory.TransportCableCar: return "SubBarPublicTransportCableCar";
                case VCategory.CargoTrain: return "SubBarPublicTransportTrain";
                case VCategory.TransportTrain: return "SubBarPublicTransportTrain";
                case VCategory.CargoShip: return "IconCargoShip";
                case VCategory.TransportShip: return "SubBarPublicTransportShip";
                case VCategory.CargoFerry: return "IconPolicyPreferFerries";
                case VCategory.TransportFerry: return "IconPolicyPreferFerries";
                case VCategory.CargoPlane: return "SubBarPublicTransportPlane";
                case VCategory.TransportPlane: return "SubBarPublicTransportPlane";
                case VCategory.CargoHelicopter: return "SubBarPublicTransportPlane";
                case VCategory.TransportHelicopter: return "SubBarPublicTransportPlane";
                case VCategory.TransportBlimp: return "IconPolicyEducationalBlimps";
                case VCategory.LocalAirTraffic: return "IconPolicyEducationalBlimps";
                case VCategory.TransportTours: return "SubBarPublicTransportTours";
                case VCategory.RaceDayCars: return "IconCitizenVehicle";
                case VCategory.Monument: return "ToolbarIconMonuments";
                case VCategory.Natural: return "ToolbarIconMonuments";
                case VCategory.Rocket: return "SubBarPublicTransportPlane";
                case VCategory.Balloon: return "IconPolicyEducationalBlimps";
                case VCategory.Meteor: return "ToolbarIconFireDepartmentHovered";
                default: return "IconPolicyNone";
            }
        }
    }
}
