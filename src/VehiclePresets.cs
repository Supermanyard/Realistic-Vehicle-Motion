// ---------------------------------------------------------------------------
// Derived from Advanced Vehicle Options (AVO).
//   Original work Copyright (C) SamsamTS and the AVO contributors.
//   AVO is licensed under the GNU General Public License version 2.
// This file was substantially modified by Ra6mt for
//   Realistic Vehicle Motion (RVM) during 2026 (versions 1.0.x - 1.2.0).
// RVM as a whole is distributed under the GNU GPL v2; see LICENSE.
// ---------------------------------------------------------------------------
using System;
using ColossalFramework;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Vehicle categories - ported verbatim from AVO's VehicleOptions.Category
    /// (output/inspection/AVO/.../VehicleOptions.cs:14-62). Kept identical so a
    /// config written by AVO maps to the same groups here.
    /// </summary>
    public enum VCategory
    {
        None = -1,
        Citizen, Bicycle, Forestry, Farming, Ore, Oil, Fishing,
        IndustryGeneric, IndustryPlayer,
        Police, Prison, FireSafety, Disaster, Healthcare, Deathcare,
        Garbage, WasteTransfer, Maintenance, PostalService, BankService,
        TransportBus, TransportIntercityBus, TransportTrolleyBus, TransportTaxi,
        TransportMetro, TransportTram, TransportMonorail, TransportCableCar,
        CargoTrain, TransportTrain,
        CargoShip, TransportShip, CargoFerry, TransportFerry,
        CargoPlane, TransportPlane, CargoHelicopter, TransportHelicopter,
        TransportBlimp, LocalAirTraffic,
        TransportTours, RaceDayCars, RaceDayBicycles,
        Monument, Natural,
        // v1.0.9: game has dedicated VehicleType bits the AVO switch ignores.
        // Rockets (ChirpX / CZ-2F / Soyuz / Saturn V) are Type 32768, and the
        // old code filed them under Monument ("纪念车"), which is wrong.
        Rocket, Balloon, Meteor
    }

    /// <summary>Which tuning parameters make sense for a given vehicle type.</summary>
    [Flags]
    public enum TuningMask
    {
        None = 0,
        Speed = 1,
        Acceleration = 2,
        Braking = 4,
        Turning = 8,
        Springs = 16,
        Dampers = 32,
        Lean = 64,
        Nod = 128,
        RoadFull = Speed | Acceleration | Braking | Turning | Springs | Dampers | Lean | Nod,
        Rail = Speed | Acceleration | Braking | Turning | Springs | Dampers,
        Propulsion = Speed | Acceleration | Braking
    }

    /// <summary>One category's recommended values. Units: speed x6.25 = km/h.</summary>
    public struct VehiclePreset
    {
        public float speed, accel, braking, turning, springs, dampers, lean, nod;

        public VehiclePreset(float sp, float ac, float br, float tu, float spr, float dam, float le, float no)
        {
            speed = sp; accel = ac; braking = br; turning = tu;
            springs = spr; dampers = dam; lean = le; nod = no;
        }
    }

    /// <summary>
    /// Category detection (ported from AVO category getter, VehicleOptions.cs:1409-1628)
    /// plus clean per-category presets from the approved design document.
    /// All decisions come from real prefab fields; nothing is guessed.
    /// </summary>
    public static class VehicleCategorizer
    {
        // v1.0.15 PRESETS — derived from the user's own AVO tuning file
        // (AdvancedVehicleOptions_VehicleData.xml, 953 vehicles), then slowed
        // down per the user's rules:
        //   * acceleration & braking at least halved vs. AVO/game default
        //   * rail (esp. trains) even gentler
        //   * emergency vehicles keep a higher top speed / stronger accel,
        //     braking about the same as ordinary cars
        //   * heavy trucks & trailers: slower accel, braking AND steering
        //
        // Units: speed x6.25 = km/h; accel/braking/turning are game multipliers.
        // v1.0.16 braking ladder (user rule): NO category uses the default 1.0.
        // Ordinary road cars brake hardest, then emergency, then heavy/goods,
        // then rail (gentlest). All speeds are whole km/h (speed x 6.25 is an
        // integer) - the user asked that speed limits never show decimals.
        private static readonly VehiclePreset Default = new VehiclePreset(20f, 0.5f, 0.9f, 0.2f, 0.95f, 0.5f, 0.5f, 0.5f);

        public static VCategory GetCategory(VehicleInfo prefab)
        {
            if (prefab == null) return VCategory.None;

            // Some workshop vehicles ship without an ItemClass; dereferencing
            // m_class below used to throw and kill the whole list fill.
            if (prefab.m_class == null) return VCategory.None;

            // AVO also reclassifies trailers to the engine's service at :1466-1477.
            if (prefab.m_trailers != null && prefab.m_trailers.Length > 0)
            {
                for (int i = 0; i < prefab.m_trailers.Length; i++)
                {
                    VehicleInfo t = prefab.m_trailers[i].m_info;
                    if (t != null && prefab.m_class.m_service != t.m_class.m_service)
                        t.m_class = prefab.m_class;
                }
            }

            int service = (int)prefab.m_class.m_service;
            int level = (int)prefab.m_class.m_level;
            int sub = (int)prefab.m_class.m_subService;
            int vt = (int)prefab.m_vehicleType;

            // ---------------------------------------------------------------
            // v1.0.9 - Type-first recognition, ahead of AVO's service/sub
            // magic numbers. Those numbers mis-file several DLC/workshop
            // assets: every rocket (Type 32768) landed in Monument ("纪念车")
            // because its service is Monument; festival balloons and meteor
            // effects likewise got grouped with unrelated vehicles. The game
            // ships explicit VehicleType bits for these, so use them first.
            // VehicleType is a bit flag, so test with &.
            // ---------------------------------------------------------------
            const int TYPE_ROCKET = 32768;   // VehicleInfo.VehicleType.Rocket
            const int TYPE_BALLOON = 16384;  // Balloon
            const int TYPE_METEOR = 256;     // Meteor
            const int TYPE_VORTEX = 512;     // Vortex
            if ((vt & TYPE_ROCKET) != 0) return VCategory.Rocket;
            if ((vt & TYPE_BALLOON) != 0) return VCategory.Balloon;
            if ((vt & (TYPE_METEOR | TYPE_VORTEX)) != 0) return VCategory.Meteor;

            // Name-based safety net for workshop assets whose m_vehicleType or
            // m_class is set wrong by the author. Only a tight, explicit list
            // is used so ordinary vehicles are never reclassified by a guess.
            // PrefabInfo.name is the asset name shown in the panel.
            string nm = prefab.name != null ? prefab.name : string.Empty;
            if (nm.Length > 0)
            {
                // Launch vehicles: several workshop rockets omit the Rocket bit.
                if (Contains(nm, "rocket", "soyuz", "saturn v", "carrier rocket"))
                    return VCategory.Rocket;
                // Police/tactical vehicles that some packs mis-tag as Garbage.
                // Skip aircraft: an LAPD helicopter must keep its flight mask
                // (Propulsion), not the road-vehicle RoadFull mask.
                if (Contains(nm, "swat", "swot", "bearcat", "lapd") &&
                    !Contains(nm, "helicopter", "airplane", "blimp"))
                    return VCategory.Police;
            }

            switch (service - 4)
            {
                default:
                    if (service != 25)
                    {
                        if (service != 28) break;
                        if (vt == 32) return VCategory.RaceDayBicycles;
                        return VCategory.RaceDayCars;
                    }
                    return VCategory.Fishing;
                case 11:
                    if (level == 3) return VCategory.Prison;
                    if (sub == 41) return VCategory.BankService;
                    return VCategory.Police;
                case 14: return VCategory.FireSafety;
                case 10:
                    if (level == 0 || level == 2) return VCategory.Healthcare;
                    return VCategory.Deathcare;
                case 9:
                    if (level == 2 || level == 3) return VCategory.WasteTransfer;
                    return VCategory.Garbage;
                case 5:
                case 7: return VCategory.Maintenance;
                case 16: return VCategory.Disaster;
                case 13:
                    if (level == 4) return VCategory.LocalAirTraffic;
                    return VCategory.Monument;
                case 0: return VCategory.Natural;
                case 17: return VCategory.IndustryPlayer;
                case 1:
                case 2:
                case 3:
                case 4:
                case 6:
                case 8:
                case 12:
                case 15: break;
            }

            switch (sub - 2)
            {
                case 8:
                    if (level == 2) return VCategory.TransportIntercityBus;
                    return VCategory.TransportBus;
                case 9: return VCategory.TransportMetro;
                case 10:
                    if (level == 0 || level == 1) return VCategory.TransportTrain;
                    return VCategory.CargoTrain;
                case 11:
                    if (level == 3) return VCategory.CargoShip;
                    if (level == 0) return VCategory.TransportShip;
                    if (level == 4) return VCategory.CargoFerry;
                    return VCategory.TransportFerry;
                case 13: return VCategory.TransportTaxi;
                case 25: return VCategory.TransportTours;
                case 12:
                    if (level == 3) return VCategory.CargoPlane;
                    if (level == 4) return VCategory.CargoHelicopter;
                    if (vt == 128) return VCategory.TransportHelicopter;
                    if (vt == 8192) return VCategory.TransportBlimp;
                    return VCategory.TransportPlane;
                case 4: return VCategory.Forestry;
                case 5: return VCategory.Farming;
                case 7: return VCategory.Ore;
                case 6: return VCategory.Oil;
                case 3: return VCategory.IndustryGeneric;
                case 14: return VCategory.TransportTram;
                case 18: return VCategory.TransportMonorail;
                case 19: return VCategory.TransportCableCar;
                case 34: return VCategory.TransportTrolleyBus;
                case 0: return VCategory.Bicycle;
                case 15: return VCategory.Maintenance;
                case 26: return VCategory.PostalService;
                default: return VCategory.Citizen;
            }
        }

        /// <summary>Case-insensitive check of an asset name against a small set
        /// of explicit tokens. Used only by the v1.0.9 workshop safety net.</summary>
        private static bool Contains(string name, params string[] tokens)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                if (name.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>Which parameters are meaningful for this category.</summary>
        public static TuningMask GetMask(VCategory cat)
        {
            switch (cat)
            {
                case VCategory.TransportMetro:
                case VCategory.TransportTrain:
                case VCategory.CargoTrain:
                case VCategory.TransportTram:
                case VCategory.TransportMonorail:
                case VCategory.TransportCableCar:
                case VCategory.TransportTrolleyBus:
                    return TuningMask.Rail;
                case VCategory.CargoShip:
                case VCategory.TransportShip:
                case VCategory.CargoFerry:
                case VCategory.TransportFerry:
                case VCategory.CargoPlane:
                case VCategory.TransportPlane:
                case VCategory.CargoHelicopter:
                case VCategory.TransportHelicopter:
                case VCategory.TransportBlimp:
                case VCategory.LocalAirTraffic:
                case VCategory.Rocket:
                case VCategory.Balloon:
                    return TuningMask.Propulsion;
                // Meteor/Vortex are visual effects with no tunable physics;
                // Propulsion keeps the panel honest (speed-related fields only
                // are shown) but presets stay at safe game defaults.
                case VCategory.Meteor:
                    return TuningMask.Propulsion;
                default:
                    return TuningMask.RoadFull;
            }
        }

        /// <summary>True when this is a rail vehicle (no lean/nod, higher damper preset).</summary>
        public static bool IsRail(VCategory cat)
        {
            return (GetMask(cat) & TuningMask.Lean) == 0 &&
                   (GetMask(cat) & TuningMask.Turning) != 0;
        }

        /// <summary>
        /// v1.0.16 presets. Baseline = the user's AVO tuning values. Speed is
        /// always a whole km/h (speed x 6.25 integral). Braking follows the
        /// user's ladder - never the default 1.0:
        ///   ordinary cars (0.9) > emergency (0.8) > heavy goods (0.7)
        ///   > buses/sanitation (0.6) > rail (0.4 / 0.3 / 0.2).
        /// Helicopter top speed is intentionally left unchanged.
        /// </summary>
        public static VehiclePreset GetPreset(VCategory cat)
        {
            switch (cat)
            {
                // --- Emergency: faster top speed & accel than ordinary cars,
                //     but braking is gentler than a road car (0.8 < 0.9) ---
                case VCategory.Police:
                case VCategory.FireSafety:
                case VCategory.Disaster:
                case VCategory.Healthcare:
                case VCategory.Deathcare:
                    return new VehiclePreset(24f, 0.7f, 0.8f, 0.2f, 0.95f, 0.5f, 0.4f, 0.4f);
                case VCategory.Prison:
                    return new VehiclePreset(22.4f, 0.6f, 0.8f, 0.2f, 0.90f, 0.5f, 0.5f, 0.5f);

                // --- Heavy goods/industry: slow accel, braking 0.7, slow steer ---
                case VCategory.Forestry:
                case VCategory.Farming:
                case VCategory.Ore:
                case VCategory.IndustryGeneric:
                case VCategory.IndustryPlayer:
                    return new VehiclePreset(12.8f, 0.45f, 0.7f, 0.05f, 0.93f, 0.5f, 0.3f, 0.3f);
                case VCategory.Oil:
                    return new VehiclePreset(10.4f, 0.45f, 0.7f, 0.05f, 0.93f, 0.5f, 0.3f, 0.3f);

                // --- Sanitation / garbage / maintenance / postal: heavy, 0.6 ---
                case VCategory.Garbage:
                case VCategory.WasteTransfer:
                case VCategory.Maintenance:
                case VCategory.PostalService:
                    return new VehiclePreset(19.2f, 0.45f, 0.6f, 0.1f, 0.90f, 0.5f, 0.3f, 0.3f);

                // --- Bus / intercity: large vehicles, 0.6 ---
                case VCategory.TransportBus:
                case VCategory.TransportIntercityBus:
                    return new VehiclePreset(20f, 0.5f, 0.6f, 0.15f, 0.90f, 0.5f, 0.15f, 0.1f);

                // --- Taxi: ordinary road car, 0.9 (road cars brake hardest) ---
                case VCategory.TransportTaxi:
                    return new VehiclePreset(20f, 0.5f, 0.9f, 0.15f, 0.95f, 0.5f, 0.4f, 0.4f);

                // --- Rail: gentle braking, whole-km/h speeds. Trains gentlest ---
                case VCategory.TransportTrain:
                    return new VehiclePreset(24f, 0.4f, 0.3f, 0.1f, 0.96f, 0.95f, 0f, 0f);
                case VCategory.CargoTrain:
                    return new VehiclePreset(24f, 0.3f, 0.2f, 0.1f, 0.96f, 0.95f, 0f, 0f);
                case VCategory.TransportMetro:
                    return new VehiclePreset(16f, 0.15f, 0.2f, 0.2f, 0.96f, 0.9f, 0f, 0f);
                case VCategory.TransportTram:
                    return new VehiclePreset(16f, 0.4f, 0.4f, 0.15f, 0.98f, 0.98f, 0f, 0f);
                case VCategory.TransportMonorail:
                    return new VehiclePreset(24f, 0.4f, 0.4f, 0.15f, 0.99f, 0.99f, 0f, 0f);
                case VCategory.TransportCableCar:
                    return new VehiclePreset(4f, 0.4f, 0.8f, 0.05f, 1f, 1f, 0f, 0f);
                case VCategory.TransportTrolleyBus:
                    return new VehiclePreset(16f, 0.4f, 0.4f, 0.15f, 0.9f, 0.5f, 0f, 0f);

                // --- Race cars: keep the extreme behaviour of the race track ---
                case VCategory.RaceDayCars: return new VehiclePreset(12f, 3f, 8f, 8f, 0.95f, 0.5f, 1f, 1f);
                case VCategory.RaceDayBicycles: return new VehiclePreset(8f, 1.5f, 8f, 8f, 0.95f, 0.5f, 1f, 1f);

                // --- Bicycle ---
                case VCategory.Bicycle:
                    return new VehiclePreset(4f, 0.25f, 0.5f, 0.2f, 0.95f, 0.5f, 0.5f, 0.5f);

                // --- Aircraft / ships: whole-km/h speeds, gentle braking ---
                case VCategory.TransportPlane:
                    return new VehiclePreset(32f, 0.75f, 0.75f, 0.01f, 0.8f, 0.5f, 0.2f, 0.2f);
                case VCategory.CargoPlane:
                    return new VehiclePreset(48f, 0.75f, 0.75f, 0.01f, 0.8f, 0.5f, 0.2f, 0.2f);
                case VCategory.TransportHelicopter:
                case VCategory.CargoHelicopter:
                    // top speed intentionally unchanged from v1.0.15 (20 gu)
                    return new VehiclePreset(20f, 0.5f, 0.8f, 0.1f, 0.9f, 0.5f, 0.2f, 0.2f);
                case VCategory.TransportShip:
                case VCategory.CargoShip:
                    return new VehiclePreset(4.8f, 0.15f, 0.15f, 0.1f, 0.8f, 0.9f, 0.05f, 0.025f);
                case VCategory.TransportFerry:
                case VCategory.CargoFerry:
                    return new VehiclePreset(17.6f, 0.75f, 0.8f, 0.3f, 0.5f, 0.5f, 0.05f, 0.05f);
                case VCategory.Fishing:
                    return new VehiclePreset(3.2f, 0.2f, 0.5f, 0.1f, 0.5f, 0.1f, 0.05f, 0.025f);

                default:
                    return Default; // Citizen, goods trucks, trailers, blimps, rockets...
            }
        }

        /// <summary>True for aircraft / helicopters / blimps.</summary>
        public static bool IsFlight(VCategory cat)
        {
            return cat == VCategory.CargoPlane || cat == VCategory.TransportPlane ||
                   cat == VCategory.CargoHelicopter || cat == VCategory.TransportHelicopter ||
                   cat == VCategory.TransportBlimp || cat == VCategory.LocalAirTraffic ||
                   cat == VCategory.Rocket || cat == VCategory.Balloon || cat == VCategory.Meteor;
        }

        /// <summary>True for ships / ferries.</summary>
        public static bool IsWater(VCategory cat)
        {
            return cat == VCategory.CargoShip || cat == VCategory.TransportShip ||
                   cat == VCategory.CargoFerry || cat == VCategory.TransportFerry;
        }

        /// <summary>
        /// Type-appropriate wording for a parameter (flight vs water vs rail),
        /// resolved through the nine-language table so no language falls back
        /// to English. When a type has no special term, the field's original
        /// localised key is used unchanged.
        /// </summary>
        public static string ParamLabel(VCategory cat, TuningMask param, string defaultKey)
        {
            bool flight = IsFlight(cat);
            bool water = IsWater(cat);
            bool rail = IsRail(cat);
            switch (param)
            {
                case TuningMask.Speed:
                    if (flight) return L.Get("tuneCruiseSpeed");
                    if (water) return L.Get("tuneSailSpeed");
                    break;
                case TuningMask.Acceleration:
                    if (flight) return L.Get("tuneClimbAccel");
                    if (rail) return L.Get("tuneTractionAccel");
                    break;
                case TuningMask.Braking:
                    if (flight) return L.Get("tuneApproachBrake");
                    break;
                case TuningMask.Turning:
                    if (rail) return L.Get("tuneTurnResponse");
                    break;
                case TuningMask.Lean:
                    if (flight || water) return L.Get("tuneRoll");
                    break;
                case TuningMask.Nod:
                    if (flight || water) return L.Get("tunePitch");
                    break;
            }
            // Generic vehicles keep their original wording in every language.
            return string.IsNullOrEmpty(defaultKey) ? param.ToString() : L.Get(defaultKey);
        }

        /// <summary>
        /// Type-appropriate tooltip key for a parameter, mirroring ParamLabel
        /// one-for-one. When a parameter is shown under a special term (flight
        /// / water / rail), its explanation must change with the term too —
        /// otherwise an aircraft "approach brake" would still show the road
        /// "braking" hint. Returns the default key for generic vehicles.
        /// </summary>
        public static string ParamTipKey(VCategory cat, TuningMask param, string defaultKey)
        {
            bool flight = IsFlight(cat);
            bool water = IsWater(cat);
            bool rail = IsRail(cat);
            switch (param)
            {
                case TuningMask.Speed:
                    if (flight) return "ttTipCruiseSpeed";
                    if (water) return "ttTipSailSpeed";
                    break;
                case TuningMask.Acceleration:
                    if (flight) return "ttTipClimbAccel";
                    if (rail) return "ttTipTractionAccel";
                    break;
                case TuningMask.Braking:
                    if (flight) return "ttTipApproachBrake";
                    break;
                case TuningMask.Turning:
                    if (rail) return "ttTipTurnResponse";
                    break;
                case TuningMask.Lean:
                    if (flight || water) return "ttTipRoll";
                    break;
                case TuningMask.Nod:
                    if (flight || water) return "ttTipPitch";
                    break;
            }
            return defaultKey;
        }
    }
}
