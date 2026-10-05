using System;
using System.IO;
using System.Linq;
using CrusaderDE;
using SHCDESE.API;
using SHCDESE.Interop;
using SHCDESE.Interop.Enums;
using UnityEngine;

namespace ByzantineNaval
{
    // Read-only audit of the exact coastline that failed in the player's
    // skirmish. It loads a local map into the hidden editor, never saves it.
    internal sealed unsafe class HeadlessShoreAudit
    {
        private readonly ShipController ships;
        private readonly string map,result;
        private int stage;
        private bool done;
        private float deadline;
        private static readonly (int x,int y)[] Clicks={
            (487,337),(490,338),(493,340),(494,339),(496,336),(525,363),
            (487,319),(488,315),(487,323),(490,329),(484,326),(483,322),
            (484,321),(485,316),(486,313),(483,314),(481,315),(481,318),
            (478,320),(476,325),(487,331),(488,330),(486,332)};
        internal static HeadlessShoreAudit Create(ShipController ships)
        {
            string[] args=Environment.GetCommandLineArgs();
            if(!args.Contains("-naval-shore-audit-test"))return null;
            int path=Array.IndexOf(args,"-naval-audit-map"),output=Array.IndexOf(args,"-naval-test-result");
            if(!Application.isBatchMode || path<0 || path+1>=args.Length || output<0 || output+1>=args.Length)
                throw new InvalidOperationException("Shore audit requires batch mode, map and result paths");
            return new HeadlessShoreAudit(ships,args[path+1],args[output+1]);
        }
        private HeadlessShoreAudit(ShipController controller,string mapPath,string resultPath)
        {ships=controller;map=Path.GetFullPath(mapPath);result=Path.GetFullPath(resultPath);deadline=Time.realtimeSinceStartup+180;}
        internal void Tick()
        {
            if(done)return;
            try
            {
                if(Time.realtimeSinceStartup>deadline)throw new TimeoutException("Shore audit stage "+stage);
                var vm=MainViewModel.Instance;
                if(stage==0)
                {
                    if(vm==null || !MainViewModel.viewModelLoaded || vm.HUDmain==null || EditorDirector.instance==null ||
                       Director.instance==null || GameMap.instance==null || spriteLoader.instance==null || !spriteLoader.instance.spritesLoaded)return;
                    if(!File.Exists(map))throw new FileNotFoundException("Audit map",map);
                    if(Director.instance.SimRunning)throw new InvalidOperationException("Refusing a running map");
                    vm.InitNewScene(Enums.SceneIDS.MapEditor);
                    try
                    {
                        if(!EditorDirector.instance.loadMapIntoEditor(map,Path.GetFileNameWithoutExtension(map)))
                            throw new InvalidOperationException("Could not load audit map");
                    }
                    catch(ArgumentNullException ex) when(ex.ParamName=="s" && Director.instance.SimRunning)
                    {
                        // This authored map has a null optional mission text.
                        // The managed editor loader already loaded the map and
                        // started simulation before forwarding that text to
                        // Encoding.GetBytes. The read-only tile audit can run.
                        EngineInterface.SetUTF8MissionText("");
                    }
                    stage=1;return;
                }
                if(!Director.instance.SimRunning)return;
                lock(ships.EngineLock)
                {
                    int matched=0,sea=0,land=0;
                    FishingSite first=null;
                    using(var writer=new StreamWriter(result+".trace"))
                    {
                        foreach(var click in Clicks)
                        {
                            if(WaterMap.IsWater(click.x,click.y))sea++;
                            if(WaterMap.IsWalkableLand(click.x,click.y))land++;
                            bool found=FishingSite.TryFindNear(click.x,click.y,WaterMap.IsWalkableLand,WaterMap.IsWater,out FishingSite site);
                            if(found){matched++;if(first==null)first=site;}
                            writer.WriteLine(click.x+","+click.y+" sea="+WaterMap.IsWater(click.x,click.y)+
                                " land="+WaterMap.IsWalkableLand(click.x,click.y)+
                                (found?" shore="+site.X+","+site.Y+" facing="+site.Direction+
                                    " berth="+site.BerthX+","+site.BerthY:" no-site"));
                        }
                    }
                    if(first==null){Finish(false,"No logged shoreline click resolves to a safe site");return;}
                    long built=GameBuildingManagerAPI.Instance.CreatePrefab(1,first.X,first.Y,
                        eMappers.MAPPER_HUNTER,3,0,true);
                    GameBuilding* carrier=null;
                    var buildings=GameBuildingManagerAPI.Instance.GetBuildingsAsSpan();
                    for(int i=0;i<buildings.Length;i++)if(buildings[i].r_BuildingType==eStructs.STRUCT_HUNTERS_HUT &&
                        buildings[i].r_TilePositionXBegin==first.X && buildings[i].r_TilePositionYBegin==first.Y &&
                        buildings[i].r_PlayerIdOwner==1)
                        {GameBuildingManagerAPI.Instance.TryGetBuildingById(i+1,out carrier);break;}
                    bool access=carrier!=null && WaterMap.IsWalkableLand(carrier->r_TileAccessPositionX,carrier->r_TileAccessPositionY);
                    string message="Archipelago shoreline clicks: "+matched+"/"+Clicks.Length+
                        " resolve to a land carrier and full 69-cell berth; "+sea+" sea, "+land+" walkable land; "+
                        "native Hunter build="+built+" at "+first.X+","+first.Y+
                        " worker entrance="+(carrier==null?"none":carrier->r_TileAccessPositionX+","+carrier->r_TileAccessPositionY)+
                        " walkable="+access;
                    Finish(built!=0 && carrier!=null && access,message);
                }
            }
            catch(Exception ex){Finish(false,ex.ToString());}
        }
        private void Finish(bool pass,string message)
        {
            done=true;NavalLog.Info("SHORE_AUDIT "+(pass?"PASS ":"FAIL ")+message);
            File.WriteAllText(result,(pass?"PASS":"FAIL")+Environment.NewLine+message);
            Application.Quit();
        }
    }
}
