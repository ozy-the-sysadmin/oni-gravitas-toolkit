using System.Collections; using System.Linq; using System.Text; using UnityEngine;
namespace ToolkitTests { public static class ArmKiln { public static IEnumerator Run(string a, StringBuilder o){ var r=new Report("ArmKiln",o);
 var kiln=Grid.Objects[71540,(int)ObjectLayer.Building]; var fab=kiln.GetComponent<ComplexFabricator>();
 kiln.GetComponent<Automatable>().SetAutomationOnly(true);
 fab.SetRecipeQueueCount(fab.GetRecipes()[3], 1);
 int drop=72814; foreach(var t in new[]{"Clay","Carbon"}){ var it=GameUtil.KInstantiate(Assets.GetPrefab(new Tag(t)), Grid.CellToPosCBC(drop, Grid.SceneLayer.Ore), Grid.SceneLayer.Ore); it.GetComponent<PrimaryElement>().Mass= t=="Clay"?100f:25f; it.SetActive(true); }
 Kit.Unpause(); SpeedControlScreen.Instance.SetSpeed(2);
 bool[] ok={false}; float t0=GameClock.Instance.GetTime();
 yield return Kit.Until(()=>fab.inStorage.MassStored()>0f || fab.CurrentWorkingOrder!=null, float.Parse(a), ok); 
 string who="?"; if(ok[0]){ yield return Kit.GameSeconds(5f,10f); }
 Kit.Pause();
 r.Info("in=["+string.Join(", ",fab.inStorage.items.Select(i=>i.PrefabID()+" "+i.GetComponent<PrimaryElement>().Mass).ToArray())+"] working="+(fab.CurrentWorkingOrder!=null)+" queue="+fab.GetRecipeQueueCount(fab.GetRecipes()[3]));
 r.Check(ok[0], "ingredients delivered to the automation-only Kiln", "after "+(GameClock.Instance.GetTime()-t0).ToString("F0")+" s");
 r.Summary(); } } }

