// SensorLimits: types a threshold into the real ThresholdSwitchSideScreen number field (field.onEndEdit, the path a
// player's Enter takes) and reads back what the sensor stores, the field text, the slider.
// arg: "list" (threshold sensor kinds in the colony with their ranges)
//      "type:<PrefabId>:<value in input units>[:<index>]"  (select the sensor, type the value)
//      "read:<PrefabId>[:<index>]"                        (print threshold of that sensor, no change)
//      "plus:<PrefabId>"                                  (press the +10 increment button)
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class SensorLimitsTest
    {
        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("SensorLimits " + arg, output);
            string[] a = arg.Split(':');
            if (a[0] == "list")
            {
                foreach (BuildingDef def in Assets.BuildingDefs)
                {
                    if (def.BuildingComplete == null || def.BuildingComplete.GetComponent<IThresholdSwitch>() == null)
                    {
                        continue;
                    }
                    var found = Kit.Find(def.PrefabID);
                    IThresholdSwitch ts = found.Count > 0 ? found[0].GetComponent<IThresholdSwitch>() : def.BuildingComplete.GetComponent<IThresholdSwitch>();
                    r.Info(def.PrefabID + " n=" + found.Count + " type=" + ts.GetType().Name + " range=" + ts.RangeMin + ".." + ts.RangeMax
                        + " inputMax=" + (found.Count > 0 ? ts.GetRangeMaxInputField().ToString() : "?") + " units=" + ts.ThresholdValueUnits()
                        + " layout=" + ts.LayoutType + (found.Count > 0 ? " thr=" + ts.Threshold + " cell=" + Kit.Cell(found[0]) : ""));
                }
                r.Summary();
                yield break;
            }
            string id = a[1];
            int index = a.Length > 3 ? int.Parse(a[3]) : (a[0] == "read" && a.Length > 2 ? int.Parse(a[2]) : 0);
            // "<PrefabId>@<cell>" picks the instance at that cell (Kit.Find's order follows the camera).
            int at = id.IndexOf('@');
            int wantCell = at > 0 ? int.Parse(id.Substring(at + 1)) : -1;
            if (at > 0) id = id.Substring(0, at);
            var list = Kit.Find(id);
            if (wantCell >= 0) { list = list.Where(g => Kit.Cell(g) == wantCell).ToList(); index = 0; }
            if (!r.Require(list.Count > index, "found " + id)) { r.Summary(); yield break; }
            GameObject go = list[index];
            IThresholdSwitch sw = go.GetComponent<IThresholdSwitch>();
            r.Info("cell=" + Kit.Cell(go) + " world=" + go.GetMyWorldId() + " RangeMax=" + sw.RangeMax + " inputMax=" + sw.GetRangeMaxInputField() + " thr before=" + sw.Threshold);
            if (a[0] == "read")
            {
                r.Info("threshold=" + sw.Threshold + " formatted=" + sw.Format(sw.Threshold, true) + " above=" + sw.ActivateAboveThreshold);
                r.Summary();
                yield break;
            }
            Kit.Focus(go, 12f);
            Kit.Select(go);
            yield return Kit.Frames(6);
            ThresholdSwitchSideScreen ss = Kit.SideScreen<ThresholdSwitchSideScreen>();
            if (!r.Require(ss != null, "side screen open")) { r.Summary(); yield break; }
            r.Info("numberInput.maxValue=" + ss.numberInput.maxValue + " slider min/max=" + ss.thresholdSlider.minValue + "/" + ss.thresholdSlider.maxValue
                + " slider active=" + ss.thresholdSlider.gameObject.activeInHierarchy + " slider value(before)=" + ss.thresholdSlider.value
                + " sliderTopValue=" + ss.thresholdSlider.GetValueForPercentage(100f));
            if (a[0] == "plus")
            {
                ss.incrementMajor.GetComponent<MultiToggle>().onClick();
            }
            else
            {
                string text = a[2];
                ss.numberInput.field.text = text;
                ss.numberInput.field.onEndEdit.Invoke(text);
            }
            yield return Kit.Frames(4);
            r.Info("after: threshold=" + sw.Threshold.ToString(CultureInfo.InvariantCulture) + " field='" + ss.numberInput.field.text + "' slider value=" + ss.thresholdSlider.value
                + " formatted=" + sw.Format(sw.Threshold, true));
            r.Summary();
        }
    }
}
