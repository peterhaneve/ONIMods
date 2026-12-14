/*
 * Copyright 2026 Peter Han
 * Permission is hereby granted, free of charge, to any person obtaining a copy of this software
 * and associated documentation files (the "Software"), to deal in the Software without
 * restriction, including without limitation the rights to use, copy, modify, merge, publish,
 * distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the
 * Software is furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in all copies or
 * substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING
 * BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
 * NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM,
 * DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
 * FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
 */

using HarmonyLib;
using KleiFormatters;
using PeterHan.PLib.Core;
using Ryu;
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

using SUFFIXES = STRINGS.UI.UNITSUFFIXES;
using TimeSlice = GameUtil.TimeSlice;

namespace PeterHan.FastTrack.UIPatches {
	/// <summary>
	/// Groups patches to improve format strings for the UI.
	/// </summary>
	public static partial class FormatStringPatches {
		[HarmonyPatch(typeof(GameUtil), nameof(GameUtil.GetBreathableString))]
		internal static class GetBreathableString_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before GetBreathableString runs.
			/// </summary>
			[HarmonyPriority(Priority.Low)]
			internal static bool Prefix(Element element, float Mass, ref string __result) {
				__result = GetBreathableString(element, Mass);
				return false;
			}
		}

		[HarmonyPatch(typeof(GameUtil), nameof(GameUtil.GetFormattedInt))]
		internal static class GetFormattedInt_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before GetFormattedInt runs.
			/// </summary>
			[HarmonyPriority(Priority.Low)]
			internal static bool Prefix(float num, TimeSlice timeSlice, ref string __result) {
				var builder = new KleiStringBuilder(stackalloc char[64]);
				if (!builder.AppendIfInfinite(num))
					// No more thousands separators in ints, it uses F0
					GameUtil.ApplyTimeSlice(num, timeSlice).ToRyuHardString(ref builder, 0);
				builder.AppendTimeSlice(timeSlice);
				__result = builder.TakeContent();
				return false;
			}
		}

		[HarmonyPatch(typeof(GameUtil), nameof(GameUtil.GetFormattedJoules))]
		internal static class GetFormattedJoules_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before GetFormattedJoules runs.
			/// </summary>
			[HarmonyPriority(Priority.Low)]
			internal static bool Prefix(float joules, string floatFormat, TimeSlice timeSlice,
					ref string __result) {
				var builder = new KleiStringBuilder(stackalloc char[64]);
				if (timeSlice == TimeSlice.PerSecond)
					GetFormattedWattage(ref builder, joules);
				else {
					var legend = JOULE_LEGEND;
					joules = GameUtil.ApplyTimeSlice(joules, timeSlice);
					float absJ = Mathf.Abs(joules);
					if (builder.AppendIfInfinite(joules))
						builder.Append(legend[0]);
					else if (absJ > 1000000.0f) {
						builder.AppendSimpleFormat(floatFormat, joules * 0.000001f);
						builder.Append(legend[2]);
					} else if (absJ > 1000.0f) {
						builder.AppendSimpleFormat(floatFormat, joules * 0.001f);
						builder.Append(legend[1]);
					} else {
						builder.AppendSimpleFormat(floatFormat, joules);
						builder.Append(legend[0]);
					}
					builder.AppendTimeSlice(timeSlice);
				}
				__result = builder.TakeContent();
				return false;
			}
		}

		[HarmonyPatch(typeof(GameUtil), nameof(GameUtil.GetHardnessString))]
		internal static class GetHardnessString_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before GetHardnessString runs.
			/// </summary>
			[HarmonyPriority(Priority.Low)]
			internal static bool Prefix(Element element, bool addColor, ref string __result) {
				__result = GetHardnessString(element, addColor);
				return false;
			}
		}

		[HarmonyPatch(typeof(GameUtil), nameof(GameUtil.GetThermalConductivityString))]
		internal static class GetThermalConductivityString_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before GetThermalConductivityString runs.
			/// </summary>
			[HarmonyPriority(Priority.Low)]
			internal static bool Prefix(Element element, bool addColor, bool addValue,
					ref string __result) {
				int index;
				if (element.thermalConductivity >= 50f)
					index = 0;
				else if (element.thermalConductivity >= 10f)
					index = 1;
				else if (element.thermalConductivity >= 2f)
					index = 2;
				else if (element.thermalConductivity >= 1f)
					index = 3;
				else
					index = 4;
				string tcText = addColor ? TC_LEGEND_COLOR[index] : TC_LEGEND[index];
				if (addValue) {
					var text = CACHED_BUILDER;
					float tc = element.thermalConductivity;
					text.Clear();
					// This is technically a LocString but we hope that it is the same...
					if (!text.AppendIfInfinite(tc))
						tc.ToRyuSoftString(text, 7);
					tcText = text.Append(" (").Append(tcText).Append(')').ToString();
				}
				__result = tcText;
				return false;
			}
		}

		[HarmonyPatch(typeof(GameUtil), nameof(GameUtil.GetUnitFormattedName), typeof(string),
			typeof(float), typeof(bool))]
		internal static class GetUnitFormattedName_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before GetUnitFormattedName runs.
			/// </summary>
			[HarmonyPriority(Priority.Low)]
			internal static bool Prefix(string name, float count, bool upperName,
					ref string __result) {
				var text = CACHED_BUILDER;
				GetUnitFormattedName(text.Clear(), name, count, upperName);
				__result = text.ToString();
				return false;
			}
		}

		#region KleiFormatters
		/// <summary>
		/// Applied to CaloriesFormatter to use Ryu for calories.
		/// </summary>
		[HarmonyPatch]
		public static class CaloriesFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(CaloriesFormatter).MakeTargetMethod(typeof(float),
					typeof(bool), typeof(TimeSlice), typeof(bool));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, bool, TimeSlice, bool> args) {
				string unit;
				float calories = args.Item1;
				var timeSlice = args.Item3;
				if (Mathf.Abs(calories) >= 1000.0f || args.Item4) {
					calories *= 0.001f;
					unit = SUFFIXES.CALORIES.KILOCALORIE;
				} else
					unit = SUFFIXES.CALORIES.CALORIE;
				GameUtil.ApplyTimeSlice(calories, timeSlice).ToStandardString(ref builder);
				if (args.Item2) {
					builder.Append(unit);
					builder.AppendTimeSlice(timeSlice);
				}
 				return false;
			}
		}

		/// <summary>
		/// Applied to DistanceFormatter to use Ryu for distances.
		/// </summary>
		[HarmonyPatch(typeof(DistanceFormatter), nameof(DistanceFormatter.AppendValue))]
		public static class DistanceFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder, float meters) {
				var legend = DISTANCE_LEGEND;
				if (builder.AppendIfInfinite(meters))
					builder.Append(legend[1]);
				else {
					float absMeters = Mathf.Abs(meters);
					if (absMeters < 1.0f) {
						(meters * 100.0f).ToRyuSoftString(ref builder, 2);
						builder.Append(legend[0]);
					} else if (absMeters < 1000.0f) {
						meters.ToRyuSoftString(ref builder, 3);
						builder.Append(legend[1]);
					} else {
						(meters * 0.001f).ToRyuSoftString(ref builder, 1);
						builder.Append(legend[2]);
					}
				}
				return false;
			}
		}
		
		/// <summary>
		/// Applied to EngineEfficiencyFormatter to use Ryu for rocket engine efficiency.
		/// </summary>
		[HarmonyPatch(typeof(EngineEfficiencyFormatter), nameof(EngineEfficiencyFormatter.
			AppendValue))]
		public static class EngineEfficiencyFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder, float amount) {
				if (!builder.AppendIfInfinite(amount))
					amount.ToRyuSoftString(ref builder, 1);
				builder.Append(' ');
				builder.Append(DISTANCE_LEGEND[2]);
				builder.Append(" /");
				builder.Append(MASS_LEGEND[1]);
				return false;
			}
		}
		
		/// <summary>
		/// Applied to FloatWithDecimalPointFormatter to use Ryu in case another base game
		/// usage other than HighEnergyParticlesFormatter uses this class.
		/// </summary>
		[HarmonyPatch(typeof(FloatWithDecimalPointFormatter), nameof(
			FloatWithDecimalPointFormatter.AppendValue))]
		public static class FloatWithDecimalPointFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder, float f) {
				if (!builder.AppendIfInfinite(f))
					f.ToRyuSoftString(ref builder, 1);
				return false;
			}
		}
		
		/// <summary>
		/// Applied to HeatEnergyFormatter to use Ryu for heat energy.
		/// </summary>
		[HarmonyPatch]
		public static class HeatEnergyFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(HeatEnergyFormatter).MakeTargetMethod(typeof(float),
					typeof(GameUtil.HeatEnergyFormatterUnit));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, GameUtil.HeatEnergyFormatterUnit> args) {
				GetFormattedHeat(ref builder, ref args, DTU_LEGEND);
 				return false;
			}
		}

		/// <summary>
		/// Applied to HeatEnergyRateFormatter to use Ryu for heat energy rates.
		/// </summary>
		[HarmonyPatch]
		public static class HeatEnergyRateFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(HeatEnergyRateFormatter).MakeTargetMethod(typeof(float),
					typeof(GameUtil.HeatEnergyFormatterUnit));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, GameUtil.HeatEnergyFormatterUnit> args) {
				GetFormattedHeat(ref builder, ref args, DTU_S_LEGEND);
 				return false;
			}
		}

		/// <summary>
		/// Applied to HighEnergyParticlesFormatter to use Ryu for radbolts.
		/// </summary>
		[HarmonyPatch]
		public static class HighEnergyParticlesFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(HighEnergyParticlesFormatter).MakeTargetMethod(typeof(float),
					typeof(TimeSlice), typeof(bool));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, TimeSlice, bool> args) {
				float units = args.Item1;
				var timeSlice = args.Item2;
				if (!builder.AppendIfInfinite(units))
					GameUtil.ApplyTimeSlice(units, timeSlice).ToRyuSoftString(ref builder, 1);
				if (args.Item3)
					// That is not how particle is spelled
					builder.Append(Mathf.Approximately(units, 1.0f) ? SUFFIXES.
						HIGHENERGYPARTICLES.PARTRICLE : SUFFIXES.
						HIGHENERGYPARTICLES.PARTRICLES);
				builder.AppendTimeSlice(timeSlice);
 				return false;
			}
		}
		
		/// <summary>
		/// Applied to MassFormatter to use Ryu for mass.
		/// </summary>
		[HarmonyPatch]
		public static class MassFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(MassFormatter).MakeTargetMethod(typeof(float), typeof(TimeSlice),
					typeof(GameUtil.MetricMassFormat), typeof(bool), typeof(string));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, TimeSlice, GameUtil.MetricMassFormat, bool, string> args) {
				GetFormattedMass(ref builder, args.Item1, args.Item2, args.Item3, args.Item4,
					args.Item5);
 				return false;
			}
		}
		
		/// <summary>
		/// Applied to PlantGrowthFormatter to use Ryu for plant growth speeds.
		/// </summary>
		[HarmonyPatch]
		public static class PlantGrowthFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(PlantGrowthFormatter).MakeTargetMethod(typeof(float),
					typeof(TimeSlice));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, TimeSlice> args) {
				float percent = args.Item1, absP = Mathf.Abs(percent);
				var timeSlice = args.Item2;
				if (!builder.AppendIfInfinite(percent)) {
					int precision;
					percent = GameUtil.ApplyTimeSlice(percent, timeSlice);
					if (absP < 0.1f)
						precision = 2;
					else if (absP < 1.0f)
						precision = 1;
					else
						precision = 0;
					percent.ToRyuSoftString(ref builder, precision);
				}
				builder.Append(PCT);
				builder.Append(' ');
				builder.Append(SUFFIXES.GROWTH);
				builder.AppendTimeSlice(timeSlice);
				return false;
			}
		}

		/// <summary>
		/// Applied to RadsFormatter to use Ryu for radiation.
		/// </summary>
		[HarmonyPatch]
		public static class RadsFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(RadsFormatter).MakeTargetMethod(typeof(float),
					typeof(TimeSlice));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, TimeSlice> args) {
				float rads = args.Item1;
				var timeSlice = args.Item2;
				if (!builder.AppendIfInfinite(rads))
					GameUtil.ApplyTimeSlice(rads, timeSlice).ToStandardString(ref builder);
				builder.Append(SUFFIXES.RADIATION.RADS);
				builder.AppendTimeSlice(timeSlice);
				return false;
			}
		}

		/// <summary>
		/// Applied to RocketRangePerCycleFormatter to use Ryu for rocket travel speeds.
		/// </summary>
		[HarmonyPatch]
		public static class RocketRangePerCycleFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(RocketRangePerCycleFormatter).MakeTargetMethod(typeof(float),
					typeof(bool));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, bool> args) {
				args.Item1.ToRyuSoftString(ref builder, 2);
				if (args.Item2) {
					builder.Append(' ');
					builder.Append(STRINGS.UI.CLUSTERMAP.TILES_PER_CYCLE);
				}
 				return false;
			}
		}

		/// <summary>
		/// Applied to RoundedJoulesFormatter to use Ryu for rounded energy values.
		/// </summary>
		[HarmonyPatch(typeof(RoundedJoulesFormatter), nameof(RoundedJoulesFormatter.
			AppendValue))]
		public static class RoundedJoulesFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder, float joules) {
				var legend = JOULE_LEGEND;
				if (builder.AppendIfInfinite(joules))
					builder.Append(legend[0]);
				else if (Mathf.Abs(joules) > 1000.0f) {
					(joules * 0.001f).ToRyuHardString(ref builder, 1);
					builder.Append(legend[1]);
				} else {
					joules.ToRyuHardString(ref builder, 1);
					builder.Append(legend[0]);
				}
				return false;
			}
		}
		
		/// <summary>
		/// Applied to SimpleValueFormatter to use Ryu for most simple floating point values.
		/// </summary>
		[HarmonyPatch]
		public static class SimpleValueFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(SimpleValueFormatter).MakeTargetMethod(typeof(float),
					typeof(TimeSlice), typeof(string));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, TimeSlice, string> args) {
				var timeSlice = args.Item2;
				float num = GameUtil.ApplyTimeSlice(args.Item1, timeSlice);
				if (!builder.AppendIfInfinite(num)) {
					string formatString = args.Item3;
					if (formatString != null)
						AppendSimpleFormat(ref builder, formatString, num);
					else if (num == 0.0f)
						builder.Append('0');
					else
						RyuFormat.ToString(ref builder, (double)num, 2,
							RyuFormatOptions.FixedMode | RyuFormatOptions.SoftPrecision |
							RyuFormatOptions.ThousandsSeparators);
				}
				builder.AppendTimeSlice(timeSlice);
				return false;
			}
		}

		/// <summary>
		/// Applied to StandardFloatFormatter to use Ryu for most simple floating point values.
		/// </summary>
		[HarmonyPatch(typeof(StandardFloatFormatter), nameof(StandardFloatFormatter.
			AppendValue))]
		public static class StandardFloatFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder, float f) {
				f.ToStandardString(ref builder);
				return false;
			}
		}
		
		/// <summary>
		/// Applied to StandardPercentageFloatFormatter to use Ryu for percentages.
		/// </summary>
		[HarmonyPatch]
		public static class StandardPercentageFloatFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(StandardPercentageFloatFormatter).MakeTargetMethod(typeof(float),
					typeof(bool));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, bool> args) {
				float percent = args.Item1;
				bool allowHundredths = args.Item2;
				if (percent == 0.0f)
					// Pretty common, make it fast
					builder.Append('0');
				else if (!builder.AppendIfInfinite(percent)) {
					int precision;
					float absP = Mathf.Abs(percent);
					// The base game uses 2dp for anything under 0.1%, 1dp for 0.1-1%, and 0dp
					// for anything higher. Improve UX a bit here by showing an extra place
					if (absP < 0.1f)
						precision = 3;
					else if (absP < 1.0f)
						precision = 2;
					else if (absP < 100.0f) {
						// New base game hack: show 99% for anything from 99-100
						if (absP > 99.0f)
							percent = (percent < 0.0f) ? -99.0f : 99.0f;
						precision = 1;
					} else
						precision = 0;
					percent.ToRyuSoftString(ref builder, precision);
				}
 				return false;
			}
		}

		/// <summary>
		/// Applied to TemperatureFormatter to use Ryu for units.
		/// </summary>
		[HarmonyPatch]
		public static class TemperatureFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(TemperatureFormatter).MakeTargetMethod(typeof(float),
					typeof(TimeSlice), typeof(GameUtil.TemperatureInterpretation), typeof(bool),
					typeof(bool));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, TimeSlice, GameUtil.TemperatureInterpretation, bool, bool> args) {
				float temperature = args.Item1;
				var timeSlice = args.Item2;
				if (args.Item3 == GameUtil.TemperatureInterpretation.Absolute)
					temperature = GameUtil.GetConvertedTemperature(temperature, args.Item5);
				else if (GameUtil.temperatureUnit == GameUtil.TemperatureUnit.Fahrenheit)
					temperature *= 1.8f;
				temperature = GameUtil.ApplyTimeSlice(temperature, timeSlice);
				if (!builder.AppendIfInfinite(temperature))
					temperature.ToRyuSoftString(ref builder, Mathf.Abs(temperature) < 0.1f ||
						ForceHighPrecisionTemperature ? 4 : 1);
				if (args.Item4)
					builder.Append(GameUtil.GetTemperatureUnitSuffix());
				builder.AppendTimeSlice(timeSlice);
				return false;
			}
		}

		/// <summary>
		/// Applied to TimeFormatter to speed up time conversions (which are very common).
		/// </summary>
		[HarmonyPatch(typeof(TimeFormatter), nameof(TimeFormatter.AppendValue))]
		public static class TimeFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder, float seconds) {
				builder.Append((int)seconds);
				builder.Append('s');
				return false;
			}
		}

		/// <summary>
		/// Applied to UnitsFormatter to use Ryu for units.
		/// </summary>
		[HarmonyPatch]
		public static class UnitsFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(UnitsFormatter).MakeTargetMethod(typeof(float),
					typeof(TimeSlice), typeof(bool), typeof(string));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, TimeSlice, bool, string> args) {
				var timeSlice = args.Item2;
				string floatFormatOverride = args.Item4;
				float units = GameUtil.ApplyTimeSlice(args.Item1, timeSlice);
				if (!builder.AppendIfInfinite(units)) {
					if (!string.IsNullOrWhiteSpace(floatFormatOverride))
						AppendSimpleFormat(ref builder, floatFormatOverride, units);
					else
						units.ToStandardString(ref builder);
				}
				if (args.Item3)
					builder.Append(Mathf.Approximately(units, 1.0f) ? UNIT : UNITS);
				builder.AppendTimeSlice(timeSlice);
				return false;
			}
		}

		/// <summary>
		/// Applied to WattageFormatter to use Ryu for wattages.
		/// </summary>
		[HarmonyPatch]
		public static class WattageFormatter_AppendValue_Patch {
			internal static bool Prepare() => FastTrackOptions.Instance.CustomStringFormat;

			internal static MethodBase TargetMethod() {
				return typeof(WattageFormatter).MakeTargetMethod(typeof(float),
					typeof(GameUtil.WattageFormatterUnit), typeof(bool));
			}

			/// <summary>
			/// Applied before AppendValue runs.
			/// </summary>
			internal static bool Prefix(ref KleiStringBuilder builder,
					ValueTuple<float, GameUtil.WattageFormatterUnit, bool> value) {
				GetFormattedWattage(ref builder, value.Item1, value.Item2, value.Item3);
				return false;
			}
		}
		#endregion
	}
}
