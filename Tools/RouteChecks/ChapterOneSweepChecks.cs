using System;
using System.Reflection;
using UnityEngine;
class RouteSweepChecks
{
    static int count;
    static void Check(bool ok, string message) { if(!ok) throw new Exception(message); count++; }
    static float Sweep(Vector3 a,Vector3 b,Vector3 obstacle,float radius) => (float)typeof(TabletopRouteGraph).GetMethod("ClearFraction",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{a,b,obstacle,radius});
    static void Main()
    {
        Check(Math.Abs(Sweep(Vector3.zero,new Vector3(10,0,0),new Vector3(1,0,0),.45f)-.055f)<.00001f,"cannot sweep through frozen leader");
        Check(Sweep(Vector3.zero,new Vector3(-10,0,0),new Vector3(1,0,0),.45f)==1,"moving away stays free");
        float corner=Sweep(Vector3.zero,new Vector3(2,0,0),new Vector3(2,0,.2f),.45f);
        Check(Vector3.Distance(new Vector3(2*corner,0,0),new Vector3(2,0,.2f))>=.44999f,"corner spacing");
        Check(Sweep(Vector3.zero,new Vector3(2,0,0),new Vector3(2,0,1),.45f)==1,"separated branch remains free");
        Check(Sweep(Vector3.zero,new Vector3(10,0,0),new Vector3(.45f,0,0),.45f)<.00001f,"touching queue cannot penetrate");
        Console.WriteLine("PASS actual TabletopRouteGraph.ClearFraction: "+count+" swept-geometry assertions (Unity managed math only; no Editor)");
    }
}
