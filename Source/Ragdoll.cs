using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Grammar;

namespace TKS_Ragdoll
{

    [DefOf]
    public static class Defs
    {
        public static RulePackDef Event_Tossed_Explosion;
        public static RulePackDef Event_Tossed_Bullet;
        public static RulePackDef Event_Tossed_Melee;
        public static RulePackDef Event_Tossed_Impact;
    }

    public class TKS_Ragdoll : Mod
    {

        static TKS_RagdollSettings settings;

        //check this before building a debug string, so the string is only built when it will be printed
        public static bool DebugEnabled => settings != null && settings.debugPrint;

        public static void DebugMessage(string message)
        {
            if (DebugEnabled)
            {
                Log.Message(message);
            }
        }

        public TKS_Ragdoll(ModContentPack content) : base(content)
        {
            settings = GetSettings<TKS_RagdollSettings>();

            Harmony harmony = new Harmony("TKS_Ragdoll");
            //Harmony.DEBUG = true;
            harmony.PatchAll();
            //Harmony.DEBUG = false;
            Log.Message($"TKS_Ragdoll: Patching finished");

        }

        private string editBufferFloat;

        public void SliderLabeled(Listing_Standard ls, string label, ref float val, string format, float min = 0f, float max = 1f, string tooltip = null)
        {
            Rect rect = ls.GetRect(Text.LineHeight);
            Rect rect2 = GenUI.Rounded(GenUI.LeftPart(rect, 0.7f));
            Rect rect3 = GenUI.Rounded(GenUI.LeftPart(GenUI.Rounded(GenUI.RightPart(rect, 0.3f)), 0.67f));
            Rect rect4 = GenUI.Rounded(GenUI.RightPart(rect, 0.1f));
            TextAnchor anchor = Text.Anchor;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(rect2, label);
            float num = Widgets.HorizontalSlider(rect3, val, min, max, true, null, null, null, -1f);
            val = num;
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(rect4, string.Format(format, val));
            if (!GenText.NullOrEmpty(tooltip))
            {
                TooltipHandler.TipRegion(rect, tooltip);
            }
            Text.Anchor = anchor;
            ls.Gap(ls.verticalSpacing);
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listingStandard = new Listing_Standard();
            listingStandard.Begin(inRect);

            listingStandard.CheckboxLabeled("TKSRagdollMass".Translate(), ref settings.adjustByMass);
            listingStandard.TextFieldNumericLabeled<int>("TKSRagdollMinStun".Translate(), ref settings.minStun, ref editBufferFloat);
            listingStandard.SubLabel("TKSRagdollMinStunDescrip".Translate(), 100.0f);
            this.SliderLabeled(listingStandard, "TKSRagdollAdjust".Translate()+": "+settings.adjust.ToString(), ref settings.adjust, "", 0.0f, 5.0f, "TKSRagdollAdjustToolTip".Translate());
#if !v1_4
            listingStandard.CheckboxLabeled("TKSRagdollUseJump".Translate(), ref settings.useJump, "TKSRagdollUseJumpToolTip".Translate());
#endif
            listingStandard.CheckboxLabeled("TKSDebugPrint".Translate(), ref settings.debugPrint);
            listingStandard.End();
            base.DoSettingsWindowContents(inRect);
        }

        public override string SettingsCategory()
        {
            return "TKSRagdollName".Translate();
        }
    }

    public class TKS_RagdollSettings : ModSettings
    {
        public bool debugPrint = false;

        public float adjust = 1.0f;

        public int minStun = 0;

        public bool adjustByMass = true;

        //toss with vanilla's PawnFlyer (jump packs, fleshbeasts) instead of the tween. Not available on 1.4
        public bool useJump = true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref debugPrint, "debugPrint");
            Scribe_Values.Look(ref adjust, "adjust");
            Scribe_Values.Look(ref minStun, "minStun");
            Scribe_Values.Look(ref adjustByMass, "adjustByMass");
            Scribe_Values.Look(ref useJump, "useJump", true);

            base.ExposeData();
        }
    }

    public class BattleLogEntry_TossImpact : BattleLogEntry_DamageTaken
    {

        public BattleLogEntry_TossImpact() : base()
        {
        }

        public BattleLogEntry_TossImpact(Pawn subject, RulePackDef eventDef, Pawn initiator, Thing edifice) : base(subject, eventDef, initiator)
        {
            this.subject = subject;

            this.initiator = initiator;

            this.eventDef = eventDef;

            this.edificeDef = edifice.def;
        }
        protected override GrammarRequest GenerateGrammarRequest()
        {
            GrammarRequest result = base.GenerateGrammarRequest();

            result.Rules.AddRange(GrammarUtility.RulesForDef("EDIFICE", this.edificeDef));

            return result;
        }

        public override bool Concerns(Thing t)
        {
            return t == this.subject || t == this.initiator;
        }

        public override IEnumerable<Thing> GetConcerns()
		{
			if (this.subject != null)
			{
				yield return this.subject;
			}
			if (this.initiator != null)
			{
				yield return this.initiator;
			}
			yield break;
		}

        public override void ExposeData()
        {
            base.ExposeData();
            //Scribe_Defs.Look<RulePackDef>(ref this.eventDef, "eventDef");
            Scribe_Defs.Look<ThingDef>(ref this.edificeDef, "edificeDef");
            //Scribe_References.Look<Pawn>(ref this.subject, "subjectPawn", true);
            //Scribe_References.Look<Pawn>(ref this.initiator, "initiatorPawn", true);
        }

        protected ThingDef edificeDef;

        protected Pawn subject;

        protected Pawn initiator;

        protected ThingDef initiatorThing;

        protected RulePackDef eventDef;
    }

    public class ModExtension_BulletToss : DefModExtension
    {
        public int tossMagnitude = 0;
        public float tossFalloff = 1.0f;
    }

    public class ModExtension_MeleeToss : DefModExtension
    {
        public int tossMagnitude = 0;
    }

    public static class TKSUtils
    {

        private static Dictionary<int, Map> allMapsByPawn = new Dictionary<int, Map>();

        public static MapComponent_Toss Tossers(this Thing th)
        {
            return th.Map.Tossers();
        }

        public static MapComponent_Toss Tossers(this Map map)
        {
            return map.GetComponent<MapComponent_Toss>();
        }

        public static void AddMap(Pawn pawn)
        {
            if (!allMapsByPawn.ContainsKey(pawn.thingIDNumber))
            {
                allMapsByPawn.Add(pawn.thingIDNumber, pawn.Map);
            }
        }

        public static void StopStun(this StunHandler stunner)
        {
            Traverse.Create(stunner).Field("stunTicksLeft").SetValue(0);
            //stunner.stunTicksLeft = 0;
        }

        public static Map GetMap(int ID)
        {
            if (allMapsByPawn.ContainsKey(ID))
            {
                return allMapsByPawn[ID];
            }

            return null;
        }
    }

    /* haven't figured out melee yet
    public class SubEffecter_Knockback : SubEffecter
    {
        public int knockbackAmount;

        public SubEffecter_Knockback(SubEffecterDef subDef, Effecter parent) : base(subDef, parent)
        {
            this.knockbackAmount = 1;
        }

        public override void SubTrigger(TargetInfo A, TargetInfo B, int overrideSpawnTick = -1)
        {
            Thing thing = B.Thing;
            Pawn pawn = thing as Pawn;
            if (pawn != null)
            {
                TKS_Ragdoll.DebugMessage("pawn " + pawn.Name + " recieves knockback in subeffector");
            }
        }
    }
    
    public class DamageWorker_Knockback : DamageWorker_AddGlobal
    {
        public override DamageWorker.DamageResult Apply(DamageInfo dinfo, Thing thing)
        {
            Pawn pawn = thing as Pawn;
            if (pawn != null)
            {
                TKS_Ragdoll.DebugMessage("pawn " + pawn.Name + " recieves knockback in damage worker");
            }
            return new DamageWorker.DamageResult();
        }
    }
    */


    public class MapComponent_Toss : MapComponent
    {

        private List<int> tossingIDs;

        private List<Thing> tossingThings;

        //flyers launched by jump tosses (thingIDNumber), so landing only applies impact/stun to our own flyers. Not saved -
        //a flight is under a second, and after a load the thing just lands without the impact or stun
        private HashSet<int> jumpFlyers;

        public MapComponent_Toss(Map map) : base(map)
        {
            this.tossingIDs = new List<int>();

            this.tossingThings = new List<Thing>();

            this.jumpFlyers = new HashSet<int>();
        }

        public void AddJumpFlyer(Thing flyer)
        {
            this.jumpFlyers.Add(flyer.thingIDNumber);
        }

        public bool IsJumpFlyer(Thing flyer)
        {
            return this.jumpFlyers.Contains(flyer.thingIDNumber);
        }

        public bool RemoveJumpFlyer(Thing flyer)
        {
            return this.jumpFlyers.Remove(flyer.thingIDNumber);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref this.tossingIDs, "tossing", LookMode.Value);
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            if (this.tossingIDs.Count == 0)
            {
                return;
            }

            //TKS_Ragdoll.DebugMessage("map " + this.map.ToString() + " currently ticking " + this.tossingThings.Count.ToString() + " Things ");// (does not include pawns): " + String.Join(", ", this.tossingThings));

            List<Thing> doneTossing = new List<Thing>();
            foreach (Thing thing in this.tossingThings)
            {
                CompTossable tossable = thing.TryGetComp<CompTossable>();
                if (tossable == null || tossable.tossing == false)
                {
                    TKS_Ragdoll.DebugMessage("map " + this.map.ToString() + " toss of "+thing.ThingID+" complete.");
                    doneTossing.Add(thing);
                    continue;
                }

                //items and corpses don't tick every tick (their tickerType isn't Normal), so tick the toss comp ourselves.
                //1.6's DoTick only ticks Normal things, so calling it left items and corpses frozen. Only the toss comp is
                //ticked - Thing.Tick in 1.4/1.5 also ran every other comp an extra time (e.g. rot). Normal things already
                //tick their comps, so they're skipped here to avoid tossing them at double speed
                if (thing.def.tickerType != TickerType.Normal)
                {
                    tossable.CompTick();
                }
            }

            foreach (Thing thing in doneTossing)
            {
                this.tossingThings.Remove(thing);
                this.tossingIDs.Remove(thing.thingIDNumber);
            }
        }
        public void TossThis(Thing thing)
        {
            TKS_Ragdoll.DebugMessage("map " + this.map.ToString() + " beginning toss of "+thing.ThingID);

            this.tossingIDs.Add(thing.thingIDNumber);
            this.tossingThings.Add(thing);
        }


        public bool ObstructionCheck(IntVec3 point)
        {
            //closed doors are walkable for pathing, so they have to be checked separately (after InBounds, GetDoor needs a valid cell)
            return (this.map.pathing.Normal.pathGrid.Walkable(point) && GenGrid.InBounds(point, map) && (point.GetDoor(map)?.Open ?? true));
        }

        public override void FinalizeInit()
        {
            
            base.FinalizeInit();

            if (this.tossingIDs == null)
            {
                this.tossingIDs = new List<int>();
            }

            //dont bother trying to restart tosses
            /*
            if (this.tossingIDs.Count!=0)
            {
                TKS_Ragdoll.DebugMessage("map " + this.map.ToString() + " finalize init: attempting to continue tossing " + this.tossingIDs.Count.ToString() + " Things ");// (does not include pawns): " + String.Join(", ", this.tossingIDs));

                List<int> removeThese = new List<int>();

                foreach (int thingID in this.tossingIDs)
                {

                    bool found = false;
                    foreach(Thing thing in this.map.GetDirectlyHeldThings().ToList<Thing>())
                    {
                        if (thing.thingIDNumber == thingID)
                        {
                            this.tossingThings.Add(thing);
                            found = true;
                        }

                        if (found)
                        {
                            break;
                        }
                    }

                    if (!found)
                    {
                        Log.Warning("unable to find thing with id " + thingID.ToString() + ", just means it wont be tossed correctly.");
                        removeThese.Add(thingID);
                    }
                }

                foreach (int thingID in removeThese)
                {
                    this.tossingIDs.Remove(thingID);
                }
                    
            }
            */
        }
    }

    public class CompTossable : ThingComp
    {

        private CompProperties_Tossable Props
        {
            get
            {
                return (CompProperties_Tossable)this.props;
            }
        }

        private float parabola(int length, float xValue)
        {
            return (-(1.0f / (float)length) * xValue * xValue) + xValue;
        }

        private void DrawLine(IntVec3 start, IntVec3 dest)
        {
            int x0 = start.x;
            int y0 = start.z;
            int x1 = dest.x;
            int y1 = dest.z;

            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int err = dx + dy, e2; /* error value e_xy */

            List<IntVec3> line = new List<IntVec3>();

            for (; ; )
            {  /* loop */
                IntVec3 pixel = new IntVec3(x0, 0, y0);
                line.Add(pixel);
                if (x0 == x1 && y0 == y1) break;
                e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; } /* e_xy+e_x > 0 */
                if (e2 <= dx) { err += dx; y0 += sy; } /* e_xy+e_y < 0 */
            }

            this.line = line;

            //TKS_Ragdoll.DebugMessage("created list of positions between start and dest: "+String.Join(", ", this.line));
        }

        public void CalculateTossFromMelee(int magnitude, Thing thing, ThingDef weaponDef, Thing source)
        {
            if (magnitude < 1) { return; }

            this.tosserId = source.thingIDNumber;

            float adjust = LoadedModManager.GetMod<TKS_Ragdoll>().GetSettings<TKS_RagdollSettings>().adjust;

            TKS_Ragdoll.DebugMessage(thing.ThingID + " recieved " + magnitude.ToString() + " magnitude at position " + thing.Position + " from melee attack from " + source.ThingID);

            Vector3 impactVector = thing.Position.ToVector3() - source.Position.ToVector3();

            TKS_Ragdoll.DebugMessage(thing.ThingID + " normalized melee vector: " + impactVector.normalized.ToString());

            float proneReduce = 1.0f;
            if (thing is Pawn)
            {
                Pawn pawn = (Pawn)thing;

                if (pawn.Downed)
                {
                    proneReduce = 0.33f;
                    TKS_Ragdoll.DebugMessage(thing.ThingID + " is downed, reducing toss distance by " + proneReduce.ToString() + "%");
                }
            }

            //adjust by mass
            bool adjustByMass = LoadedModManager.GetMod<TKS_Ragdoll>().GetSettings<TKS_RagdollSettings>().adjustByMass;
            float massAdjust;

            //only adjust by mass for pawns
            if (adjustByMass && (thing is Pawn))
            {
                float massUsed = CollectionsMassCalculator.MassUsage<Thing>(new List<Thing>() { thing }, IgnorePawnsInventoryMode.DontIgnore, true, false);
                massAdjust = 60.0f / massUsed;
                TKS_Ragdoll.DebugMessage(thing.ThingID + " weighs " + massUsed.ToString() + ", adjusting by " + massAdjust.ToString());
            }
            else
            {
                massAdjust = 1.0f;
            }

            Vector3 tossVector = impactVector.normalized * (magnitude * proneReduce * adjust * massAdjust);

            TKS_Ragdoll.DebugMessage(thing.ThingID + " toss Vector: " + tossVector.ToString());

            Vector3 tossPoint = tossVector + thing.Position.ToVector3();
            IntVec3 tossPointVec3 = tossPoint.ToIntVec3();

            TKS_Ragdoll.DebugMessage(thing.ThingID + " tossing to " + tossPointVec3.ToString());

            //stop pawns from moving
            if (thing != null && thing is Pawn)
            {
                Pawn pawn = (Pawn)thing;

                if (source != null)
                {
                    Find.BattleLog.Add(new BattleLogEntry_Event(pawn, Defs.Event_Tossed_Melee, source));
                }
            }

            this.StartToss(thing.Position, tossPointVec3, source);

        }

        public void CalculateTossFromBullet(int magnitude, float falloff, Thing thing, ThingDef weaponDef, Thing source)
        {
            if (magnitude <1) { return; }

            this.tosserId = source.thingIDNumber;

            float adjust = LoadedModManager.GetMod<TKS_Ragdoll>().GetSettings<TKS_RagdollSettings>().adjust;

            TKS_Ragdoll.DebugMessage(thing.ThingID + " recieved " + magnitude.ToString() + " magnitude (falloff "+falloff.ToString()+") at position " + thing.Position + " from bullet from "+source.ThingID);

            Vector3 impactVector = thing.Position.ToVector3() - source.Position.ToVector3();

            TKS_Ragdoll.DebugMessage(thing.ThingID + " normalized bullet vector: " + impactVector.normalized.ToString());

            //determine falloff
            float range = weaponDef.Verbs.First().range;
            float distanceTravelled = impactVector.magnitude;

            //if pawn is prone reduce by 66%
            float proneReduce = 1.0f;
            if (thing is Pawn)
            {
                Pawn pawn = (Pawn)thing;

                if (pawn.Downed)
                {
                    proneReduce = 0.33f;
                    TKS_Ragdoll.DebugMessage(thing.ThingID + " is downed, reducing toss distance by "+proneReduce.ToString()+"%");
                }
            }

            float reduceBy = (Mathf.Abs(impactVector.magnitude) / range) * falloff;

            TKS_Ragdoll.DebugMessage(thing.ThingID + " range of weapon & falloff reduces impact magnutide by "+reduceBy.ToString());

            //adjust by mass
            bool adjustByMass = LoadedModManager.GetMod<TKS_Ragdoll>().GetSettings<TKS_RagdollSettings>().adjustByMass;
            float massAdjust;

            //only adjust by mass for pawns
            if (adjustByMass && (thing is Pawn))
            {
                float massUsed = CollectionsMassCalculator.MassUsage<Thing>(new List<Thing>() { thing }, IgnorePawnsInventoryMode.DontIgnore, true, false);
                massAdjust = 60.0f / massUsed;
                TKS_Ragdoll.DebugMessage(thing.ThingID + " weighs " + massUsed.ToString() + ", adjusting by " + massAdjust.ToString());
            }
            else
            {
                massAdjust = 1.0f;
            }

            Vector3 tossVector = impactVector.normalized * (magnitude * proneReduce * adjust * massAdjust * (1.0f - reduceBy));

            TKS_Ragdoll.DebugMessage(thing.ThingID + " toss Vector: " + tossVector.ToString());

            Vector3 tossPoint = tossVector + thing.Position.ToVector3();
            IntVec3 tossPointVec3 = tossPoint.ToIntVec3();

            TKS_Ragdoll.DebugMessage(thing.ThingID + " tossing to " + tossPointVec3.ToString());

            //stop pawns from moving
            if (thing != null && thing is Pawn)
            {
                Pawn pawn = (Pawn)thing;

                if (source != null)
                {
                    Find.BattleLog.Add(new BattleLogEntry_Event(pawn, Defs.Event_Tossed_Bullet, source));
                }
            }

            this.StartToss(thing.Position, tossPointVec3, source);

        }

        public void CalculateTossFromExplosion(Explosion explosion, Thing thing)
        {
            if (this.tosserId == explosion.thingIDNumber)
            {
                TKS_Ragdoll.DebugMessage(explosion.ThingID + " is already tossing "+thing.ThingID);
                return;
            } else
            {
                this.tosserId = explosion.thingIDNumber;
            }

            float damage = explosion.GetDamageAmountAt(thing.Position) / 10f;

            TKS_Ragdoll.DebugMessage(thing.ThingID + " recieved " + damage.ToString() + " damage at position "+thing.Position+" from explosion at position "+explosion.Position);

            if (damage == 0.0f)
            {
                TKS_Ragdoll.DebugMessage(explosion.ThingID + " no toss since no damage");
                return;
            } else if (explosion.radius==0) {
                TKS_Ragdoll.DebugMessage(explosion.ThingID + " no toss since no radius (probably spew-style affect)");
                return;
            }

            //adjust damage based on type (emp damage should toss less than explosion)
            if (explosion.damType == DamageDefOf.Bomb)
            {
                this.damage = damage;
            } else
            {
                TKS_Ragdoll.DebugMessage(explosion.ThingID + " reducing damage by 80% due to damage type "+explosion.damType);
                this.damage = damage * .25f;
            }

            float adjust = LoadedModManager.GetMod<TKS_Ragdoll>().GetSettings<TKS_RagdollSettings>().adjust;

            if (!explosion.damageFalloff)
            {
                //adjust value at cell
                adjust = (explosion.radius - thing.Position.DistanceTo(explosion.Position)) / explosion.radius;
                TKS_Ragdoll.DebugMessage(explosion.ThingID + " no falloff, adjusting toss distance by " + adjust.ToString());

            }

            Vector3 impactVector = new Vector3();

            if (thing.Position.ToVector3() != explosion.Position.ToVector3())
            {
                impactVector = thing.Position.ToVector3() - explosion.Position.ToVector3();
            }
            else
            {
                //toss randomly
                IntVec3 above = new IntVec3(Mathf.RoundToInt(UnityEngine.Random.Range(-1, 1)), 0, Mathf.RoundToInt(UnityEngine.Random.Range(-1, 1)));
                IntVec3 up = thing.Position + above;
                impactVector = thing.Position.ToVector3() - up.ToVector3();
            }

            impactVector = impactVector.normalized;

            TKS_Ragdoll.DebugMessage(thing.ThingID + " normalized explosion vector: " + impactVector.ToString());

            //adjust by mass
            bool adjustByMass = LoadedModManager.GetMod<TKS_Ragdoll>().GetSettings<TKS_RagdollSettings>().adjustByMass;
            float massAdjust;

            //only adjust by mass for pawns
            if (adjustByMass && (thing is Pawn))
            {
                float massUsed = CollectionsMassCalculator.MassUsage<Thing>(new List<Thing>() { thing }, IgnorePawnsInventoryMode.DontIgnore, true, false);
                massAdjust = 60.0f / massUsed;
                TKS_Ragdoll.DebugMessage(thing.ThingID + " weighs " + massUsed.ToString()+", adjusting by "+massAdjust.ToString());
            } else
            {
                massAdjust = 1.0f;
            }

            Vector3 tossVector = impactVector * (this.damage * adjust * massAdjust);

            TKS_Ragdoll.DebugMessage(thing.ThingID + " toss Vector: " + tossVector.ToString());

            Vector3 tossPoint =  tossVector + thing.Position.ToVector3();
            IntVec3 tossPointVec3 = tossPoint.ToIntVec3();

            TKS_Ragdoll.DebugMessage(thing.ThingID + " tossing to " + tossPointVec3.ToString());

            LocalTargetInfo tossDest = new LocalTargetInfo(tossPointVec3);

            //stop pawns from moving

            if (thing is Pawn)
            {
                Pawn pawn = (Pawn)thing;

                Find.BattleLog.Add(new BattleLogEntry_Event(pawn, Defs.Event_Tossed_Explosion, explosion.instigator));
            }

            this.StartToss(thing.Position, tossPointVec3, explosion.instigator);

        }

        public void StartToss(IntVec3 start, IntVec3 dest, Thing instigator, int mapNumber = 0)
        {


            ThingWithComps thing = this.parent;
            this.instigator = instigator;

            if (thing == null)
            {
                Log.Warning("attempt begin toss with null object");
                return;
            }

            Map map = thing.Map;

            if (map == null)
            {
                //try through ID
                if (mapNumber == 0) { mapNumber = thing.thingIDNumber; };

                map = TKSUtils.GetMap(mapNumber);

                if (map == null)
                {
                    Log.Warning("attempt to begin toss without map");
                    return;
                }
                
            }

            int currentTick = Find.TickManager.TicksGame;

            //check if we're already tossing, add new vector for maximum fun
            IntVec3 addVec = new IntVec3(0, 0, 0);
            if (this.tossing)
            {
                addVec = this.destination - thing.Position;
                TKS_Ragdoll.DebugMessage(thing.ThingID + " already being tossed, adding "+addVec+" to vector");
                this.tossRate -= 1;
                if (this.tossRate < 1) { this.tossRate = 1; }
            } 

            this.tossing = true;
            this.progress = 1;
            this.tweenProgress = 1;
            this.destination = dest + addVec;
            this.hitSomething = null;
            this.start = start;

            //add some jitter to start tick so all objects that got exploded dont tick on the same tick
            this.startTick = currentTick + Mathf.RoundToInt(UnityEngine.Random.Range(-1, 1));
            this.tweenPoint = start.ToVector3();

            DrawLine(this.start, this.destination);

            MapComponent_Toss tossComponent = map.GetComponent<MapComponent_Toss>();

            if (line[0]==line.Last())
            {
                TKS_Ragdoll.DebugMessage(thing.ThingID + " cacnel toss as first point is same as last");
                StopToss(moved: false);
                return;

            }

            //add height (doesnt render anything by default)
            /*
            int y = 0;
            List<IntVec3> lineWithHeight = new List<IntVec3>();
            foreach (IntVec3 linePoint in line)
            {
                float height = parabola(line.Count()-1, y);
                //TKS_Ragdoll.DebugMessage("adding " + height.ToString() + " to point " + y.ToString());
                lineWithHeight.Add(new IntVec3(linePoint.x, (int)Math.Round(height), linePoint.z));
                y += 1;
            }
            this.line = lineWithHeight;
            */

            TKS_Ragdoll.DebugMessage(thing.ThingID + " toss begun on tick "+ currentTick.ToString()+" from " + start.ToString() + " to " + dest.ToString()+ ": ["+String.Join(", ", this.line)+"]");

            this.tossVector = -(dest.ToVector3() - start.ToVector3()).normalized;
            this.tossAngle = Vector3.Angle(start.ToVector3(), dest.ToVector3());

#if !v1_4
            if (LoadedModManager.GetMod<TKS_Ragdoll>().GetSettings<TKS_RagdollSettings>().useJump && StartJump(map))
            {
                return;
            }
#endif

            if (!(thing is Pawn))
            {
                map.Tossers().TossThis(thing);
            }
            else
            {
                //try to stop them from what they're doing
                Pawn pawn = (Pawn)thing;
                //stopped here rather than when the toss is worked out: a toss too short to move them (a heavy pawn, a weak hit)
                //must leave the pather alone, or their job waits forever for a path that was stopped (the pawn freezes)
                pawn.pather?.StopDead();

                if (pawn?.jobs?.curDriver != null && !pawn.Drafted)
                {
                    pawn.jobs.curDriver.EndJobWith(JobCondition.InterruptForced);
                }
                Pawn_StanceTracker stances = pawn.stances;

                if (stances != null)
                {
                    StunHandler stunner = stances.stunner;
                    if (stunner != null)
                    {
                        if (stunner.Stunned)
                        {
                            stunner.StopStun();
                        }
                    }
                }
            }
        }

        public override void CompTick()
        {
            //only pawns tick here by default so we use the mapcomponent tick to force all things to tick
            //TKS_Ragdoll.DebugMessage(thing.ThingID + " is ticking");

            base.CompTick();
            if (!this.tossing)
            {
                return;
            }

            ThingWithComps thing = this.parent;

            if (thing == null || thing.Destroyed)
            {
                TKS_Ragdoll.DebugMessage(thing.ThingID + " toss ended due to null");
                StopToss();
                return;
            }

            int currentTick = Find.TickManager.TicksGame;

            IntVec3 currentPoint = thing.Position;

            if ((currentTick - this.startTick) % tossRate == 0)
            {
                TKS_Ragdoll.DebugMessage(thing.ThingID + " is being tossed (tick " + currentTick.ToString() + ", startTick: " + this.startTick.ToString() + ")");

                IntVec3 newPoint;
                //push along
                if (this.progress >= (this.line.Count() - 1))
                {
                    newPoint = this.line.Last();
                }
                else
                {
                    newPoint = this.line[progress];
                }

                MapComponent_Toss tossComponent = thing.Map.GetComponent<MapComponent_Toss>();

                if (!tossComponent.ObstructionCheck(newPoint))
                {
                    Log.Warning("Cancelling toss to " + newPoint.ToString() + " due to obstruction, out of bounds");


                    Building edifice = null;
                    //check for impact
                    if (newPoint.InBounds(tossComponent.map))
                    {
                        edifice = newPoint.GetEdifice(tossComponent.map);
                    }

                    if (edifice != null)
                    {
                        this.hitSomething = edifice;
                    }

                    StopToss();
                    return;
                }

                TKS_Ragdoll.DebugMessage(thing.ThingID + " setting to " + newPoint.ToString());

                thing.Position = newPoint;

                this.progress += 1;

                this.tweenProgress = 1;

                if (newPoint == this.destination || (newPoint.x == this.destination.x && newPoint.z == this.destination.z))
                {
                    TKS_Ragdoll.DebugMessage(thing.ThingID + " toss complete");
                    thing.Position = new IntVec3(thing.Position.x, 0, thing.Position.z);
                    StopToss();
                    return;
                }

            }
            else
            {
                //tween non-pawn objects
                if (!(thing is Pawn))
                {
                    float percentage = (float)this.tweenProgress / (float)tossRate;
                    //TKS_Ragdoll.DebugMessage(thing.ThingID + " tween is "+percentage.ToString()+"% done");
                    Vector3 tweenPoint = percentage * this.tossVector;
                    TKS_Ragdoll.DebugMessage(thing.ThingID + " tween point " + tweenPoint);
                    tweenPoint = currentPoint.ToVector3() - tweenPoint;
                    TKS_Ragdoll.DebugMessage(thing.ThingID + " tweening to " + tweenPoint);

                    this.tweenPoint = tweenPoint;
                    //thing.Draw();
                    if (thing != null && !thing.Destroyed)
                    {
#if v1_4
                        thing.DrawAt(tweenPoint);
#else
                        //thing.DynamicDrawPhaseAt(DrawPhase.ParallelPreDraw, tweenPoint);
                        thing.DrawNowAt(tweenPoint);
#endif
                    }

                    this.tweenProgress += 1;

                }
            }


        }

#if !v1_4
        //jump toss style: fly to the last clear cell of the line with vanilla's PawnFlyer. Returns false if the flyer
        //couldn't be made, so the caller falls back to the tween
        private bool StartJump(Map map)
        {
            ThingWithComps thing = this.parent;
            MapComponent_Toss tossComponent = map.Tossers();

            //stop where the tween would: before the first cell that's blocked (wall, closed door, map edge)
            int landing = 0;
            for (int i = 1; i < this.line.Count; i++)
            {
                if (!tossComponent.ObstructionCheck(this.line[i]))
                {
                    if (this.line[i].InBounds(map))
                    {
                        this.hitSomething = this.line[i].GetEdifice(map);
                    }
                    break;
                }
                landing = i;
            }

            //StopToss bases the impact damage on how far along the line the toss got, as the tween does at the blocked cell
            this.progress = landing + 1;

            //not tossing while in the air: the thing is despawned inside the flyer, and StopToss runs on landing
            this.tossing = false;

            if (landing == 0)
            {
                //blocked straight away - impact (if any) without moving
                StopToss(moved: false);
                return true;
            }

            if (TKS_Ragdoll.DebugEnabled)
            {
                TKS_Ragdoll.DebugMessage(thing.ThingID + " jumping to " + this.line[landing] + (this.hitSomething != null ? ", will hit " + this.hitSomething.ThingID : ""));
            }

            return JumpToss.Launch(thing, this.line[landing], map);
        }
#endif

        public void StopToss(bool dead=false, bool landedFromJump=false, bool moved=true)
        {
            this.tossing = false;
            this.tosserId = 0;
            this.tossRate = 4;

            ThingWithComps thing = this.parent;

            if (thing == null || thing.Destroyed || dead) { return; }

            int stunTicks = LoadedModManager.GetMod<TKS_Ragdoll>().GetSettings<TKS_RagdollSettings>().minStun;

            //do impact if any
            if (this.hitSomething != null)
            {
                TKS_Ragdoll.DebugMessage(thing.ThingID+" hits "+this.hitSomething.ThingID);

                stunTicks += 125;
            }

            //just pawns for now
            if (!(thing is Pawn))
            {
                return; 
            }

            Pawn pawn = thing as Pawn;

            if (this.hitSomething!= null)
            {
                Pawn_DrawTracker drawer = pawn.Drawer;

                JitterHandler jitterer = Traverse.Create(drawer).Field("jitterer").GetValue<JitterHandler>();

                jitterer.AddOffset(0.17f, this.tossAngle);

                //get the magnitude of the impact
                float magnitude = 1.0f - ((float)this.progress / (float)this.line.Count);

                int impactDamage = (int)(magnitude * damage);

                TKS_Ragdoll.DebugMessage(thing.ThingID + " recieves " + impactDamage.ToString() + " damage from impact (magnitude " + magnitude.ToString() + ")");

                if (impactDamage != 0)
                {
                    List<BodyPartDef> possibleImpacts = new List<BodyPartDef>() { BodyPartDefOf.Arm, BodyPartDefOf.Leg, BodyPartDefOf.Head, BodyPartDefOf.Torso};

                    possibleImpacts.Shuffle();

                    var parts = pawn.health.hediffSet.GetNotMissingParts();

                    BodyPartRecord partToHit = null;

                    foreach (BodyPartDef partDef in possibleImpacts)
                    {
                        partToHit = parts.Where(x => x.def == partDef).FirstOrDefault();
                        if (partToHit == null) { continue; };
                    }

                    if (partToHit != null)
                    {
                        float armorPenetration = 0.0f;

                        TKS_Ragdoll.DebugMessage(thing.ThingID + " recieves damage at part " + partToHit.def.defName);
                        DamageInfo dinfo = new DamageInfo(DamageDefOf.Blunt, impactDamage, armorPenetration, this.tossAngle, null, partToHit, null, DamageInfo.SourceCategory.ThingOrUnknown, null, false, true);

                        LogEntry entry = null;
                        if (this.instigator != null && this.instigator is Pawn)
                        {
                            entry = new BattleLogEntry_TossImpact(pawn, Defs.Event_Tossed_Impact, (Pawn)instigator, this.hitSomething);
                            Find.BattleLog.Add(entry);
                        }
                        var result = pawn.TakeDamage(dinfo);

                        if (entry != null)
                        {
                            //this cast is unavailable in the game for some reason, so we'll skip it
                            result.AssociateWithLog((BattleLogEntry_TossImpact)entry);
                        }
                        

                    }
                }

            }

            Pawn_StanceTracker stances = pawn?.stances;
            if (stances != null)
            {
                StunHandler stunner = stances.stunner;
                if (stunner != null)
                {
                    if (!pawn.Downed && stunTicks!=0)
                    {
                        TKS_Ragdoll.DebugMessage(thing.ThingID + " stunned for " + stunTicks.ToString() + " ticks");
                        stunner.StunFor(stunTicks, thing, false, true);
                    }
                }
            }

            //reset the pather after a tween moved them, and end the job they picked up during it - just stopping the pather leaves
            //that job waiting forever for a path that isn't moving (the pawn freezes); vanilla teleports end the job the same way.
            //not after a jump: the flyer has already restored the pawn's job, which set a new path, and the respawn reset the pather.
            //not if they never moved: their job and path are untouched
            if (pawn.pather != null && pawn.Spawned && moved && !landedFromJump)
            {
                pawn.Notify_Teleported(endCurrentJob: true, resetTweenedPos: false);
            }

        }

        public bool tossing = false;

        public IntVec3 destination;

        public Vector3 tweenPoint;

        private int tosserId = 0;

        private int tossRate = 4;

        private Vector3 tossVector;

        private float tossAngle;

        private float damage;

        private IntVec3 start;

        private int progress;

        private int tweenProgress;

        private int startTick;

        private List<IntVec3> line;

        private Thing hitSomething = null;

        private Thing instigator = null;


    }

#if !v1_4
    //launches things with vanilla's PawnFlyer for the jump toss style
    public static class JumpToss
    {
        //PawnFlyer.MakeFlyer only takes pawns, so items and corpses get these set directly (same fields in 1.5 and 1.6)
        private static readonly AccessTools.FieldRef<PawnFlyer, Vector3> startVecRef = AccessTools.FieldRefAccess<PawnFlyer, Vector3>("startVec");
        private static readonly AccessTools.FieldRef<PawnFlyer, IntVec3> destCellRef = AccessTools.FieldRefAccess<PawnFlyer, IntVec3>("destCell");
        private static readonly AccessTools.FieldRef<PawnFlyer, float> flightDistanceRef = AccessTools.FieldRefAccess<PawnFlyer, float>("flightDistance");

        public static bool Launch(Thing thing, IntVec3 dest, Map map)
        {
            PawnFlyer flyer;

            if (thing is Pawn pawn)
            {
                //as JumpUtility.DoJump does: the flyer suspends the pawn's job and restores it (and drafting) on landing
                bool selected = Find.Selector.IsSelected(pawn);
                flyer = PawnFlyer.MakeFlyer(ThingDefOf.PawnFlyer, pawn, dest, null, null);
                if (flyer == null)
                {
                    return false;
                }
                map.Tossers().AddJumpFlyer(flyer);
                GenSpawn.Spawn(flyer, dest, map);
                if (selected)
                {
                    Find.Selector.Select(pawn, false, false);
                }
                return true;
            }

            //items and corpses: build the flyer the way MakeFlyer does for a pawn
            IntVec3 start = thing.Position;
            flyer = (PawnFlyer)ThingMaker.MakeThing(ThingDefOf.PawnFlyer);
            startVecRef(flyer) = thing.TrueCenter();
            flyer.Rotation = thing.Rotation;
            flightDistanceRef(flyer) = start.DistanceTo(dest);
            destCellRef(flyer) = dest;

            thing.DeSpawn(DestroyMode.WillReplace);
            if (!flyer.GetDirectlyHeldThings().TryAdd(thing))
            {
                //put it back where it was
                GenSpawn.Spawn(thing, start, map);
                return true;
            }

            map.Tossers().AddJumpFlyer(flyer);
            GenSpawn.Spawn(flyer, dest, map);
            return true;
        }
    }

    [HarmonyPatch(typeof(PawnFlyer))]
    public static class PawnFlyer_patches
    {
        //vanilla jumps all peak at heightFactor (2) cells whatever the distance; tosses rise this much per cell flown instead
        private const float jumpHeightPerCell = 0.1f;

        private static readonly AccessTools.FieldRef<PawnFlyer, float> effectiveHeightRef = AccessTools.FieldRefAccess<PawnFlyer, float>("effectiveHeight");
        private static readonly AccessTools.FieldRef<PawnFlyer, float> flightDistanceRef = AccessTools.FieldRefAccess<PawnFlyer, float>("flightDistance");
        private static readonly AccessTools.FieldRef<PawnFlyer, Vector3> groundPosRef = AccessTools.FieldRefAccess<PawnFlyer, Vector3>("groundPos");
        private static readonly AccessTools.FieldRef<PawnFlyer, Vector3> effectivePosRef = AccessTools.FieldRefAccess<PawnFlyer, Vector3>("effectivePos");

        //lower our flyers' arc. vanilla draws the pawn at effectivePos (not DrawPos), so rebuild it here with our peak -
        //same formula as vanilla, written whole rather than adjusted, since 1.6 skips the recompute within a tick
        [HarmonyPatch(typeof(PawnFlyer), "RecomputePosition")]
        [HarmonyPostfix]
        public static void RecomputePosition_Postfix(PawnFlyer __instance)
        {
            Map map = __instance.Map;
            if (map == null || !map.Tossers().IsJumpFlyer(__instance))
            {
                return;
            }

            float height = effectiveHeightRef(__instance);
            float peak = Mathf.Min(jumpHeightPerCell * flightDistanceRef(__instance), __instance.def.pawnFlyer.heightFactor);
            effectivePosRef(__instance) = groundPosRef(__instance) + Altitudes.AltIncVect * height + Vector3.forward * (peak * height);
        }

        //remember what one of our flyers is carrying - it's dropped (and the flyer emptied) during RespawnPawn
        [HarmonyPatch(typeof(PawnFlyer), "RespawnPawn")]
        [HarmonyPrefix]
        public static void RespawnPawn_Prefix(PawnFlyer __instance, out Thing __state)
        {
            __state = null;

            ThingOwner held = __instance.GetDirectlyHeldThings();
            if (__instance.Map != null && held.Count > 0 && __instance.Map.Tossers().RemoveJumpFlyer(__instance))
            {
                __state = held[0];
            }
        }

        //landed: impact damage and stun, as at the end of a tween
        [HarmonyPatch(typeof(PawnFlyer), "RespawnPawn")]
        [HarmonyPostfix]
        public static void RespawnPawn_Postfix(Thing __state)
        {
            if (__state == null || !__state.Spawned)
            {
                return;
            }

            if (TKS_Ragdoll.DebugEnabled)
            {
                TKS_Ragdoll.DebugMessage(__state.ThingID + " jump landed at " + __state.Position);
            }
            __state.TryGetComp<CompTossable>()?.StopToss(landedFromJump: true);
        }
    }
#endif

    public class CompProperties_Tossable : CompProperties
    {
        public CompProperties_Tossable()
        {
            this.compClass = typeof(CompTossable);
        }

        public float adjustIntensity;
    }

    [HarmonyPatch(typeof(Pawn_JobTracker))]
    public static class Pawn_JobTracker_patches
    {
        [HarmonyPatch(typeof(Pawn_JobTracker), "TryFindAndStartJob")]
        [HarmonyPrefix]
        public static bool TryFindAndStartJob_Prefix(Pawn_JobTracker __instance)
        {
            Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();

            CompTossable tossable = pawn.TryGetComp<CompTossable>();

            if (tossable != null && tossable.tossing)
            {
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Pawn))]
    public static class Pawn_patches
    {

        [HarmonyPatch(typeof(Pawn), "Kill")]
        [HarmonyPrefix]
        public static bool Kill_Prefix(DamageInfo? dinfo, Hediff exactCulprit, Pawn __instance)
        {
            TKSUtils.AddMap(__instance);

            return true;
        }


        [HarmonyPatch(typeof(Pawn), "MakeCorpse", new Type[] { typeof(Building_Grave), typeof(Building_Bed) })]
        [HarmonyPostfix]
        public static void MakeCorpse_postfix(Building_Grave assignedGrave, Building_Bed currentBed, ref Pawn __instance, ref Corpse __result)
        {

            CompTossable tossable = __instance.TryGetComp<CompTossable>();

            if (tossable == null)
            {
                return;
            }

            if (tossable.tossing)
            {
                TKS_Ragdoll.DebugMessage(__instance.Name+" ("+__instance.ThingID+") died during toss at "+__instance.Position+", attempting to toss corpse to toss destination "+tossable.destination.ToString());
                CompTossable tossableCorpse = __result.TryGetComp<CompTossable>();

                if (tossableCorpse != null)
                {
                    IntVec3 startPoint = __instance.Position;
                    IntVec3 destination = tossable.destination;
                    tossableCorpse.StartToss(startPoint, destination, null, __instance.thingIDNumber);

                    //__instance.DeSpawn(DestroyMode.Vanish);

                } else
                {
                    TKS_Ragdoll.DebugMessage(__instance.Name + " corpse is not tossable");
                }

            }
        }
    }

    [HarmonyPatch(typeof(ThingDefGenerator_Corpses))]
    public static class Corpses_patches
    {
        [HarmonyPatch(typeof(ThingDefGenerator_Corpses), "ImpliedCorpseDefs")]
        [HarmonyPostfix]
        static IEnumerable<ThingDef> Postfix(IEnumerable<ThingDef> thingDefs)
        {
            foreach (ThingDef def in thingDefs)
            {
                def.comps.Add(new CompProperties_Tossable());
                //TKS_Ragdoll.DebugMessage("created corpse for "+def.defName+" with comps "+ String.Join(", ", def.comps));
                yield return def;
            }
        }
    }

    
    [HarmonyPatch(typeof(Explosion))]
    public static class Explosion_patches
    {
        //explosion damage types that shouldn't toss. Built once - AffectCell runs for every cell of every explosion
        private static readonly List<DamageDef> damageTypesToIgnore = new List<DamageDef>() { DamageDefOf.Extinguish, DamageDefOf.Smoke, DamageDefOf.ToxGas };

        //reused copy of a cell's things for AffectCell (explosions run on the main thread, one cell at a time)
        private static readonly List<Thing> tmpThings = new List<Thing>();

        [HarmonyPatch(typeof(Explosion), "AffectCell")]
        [HarmonyPostfix]

        public static void AffectCell(IntVec3 c, Explosion __instance)
        {
            if (!c.InBounds(__instance.Map))
            {
                return;
            }
            if (__instance.excludeRadius > 0f && (float)c.DistanceToSquared(__instance.Position) < __instance.excludeRadius * __instance.excludeRadius)
            {
                return;
            }

            //check for explosion types that shouldn't toss (or maybe will toss by an arbitrary amount?)
            if (__instance.damType != null && (damageTypesToIgnore.Contains(__instance.damType) || __instance.damType.harmsHealth!=true)) { 
                TKS_Ragdoll.DebugMessage("ignoring damage of type "+ __instance.damType.defName);
                return;
            }


            //loop over a copy: a jump toss despawns the thing into its flyer, which removes it from the cell's thing list
            tmpThings.Clear();
            tmpThings.AddRange(c.GetThingList(__instance.Map));
            foreach (Thing thing in tmpThings)
            {
                if (!thing.Spawned)
                {
                    continue;
                }

                CompTossable tossable = thing.TryGetComp<CompTossable>();

                if (tossable != null)
                {
                    tossable.CalculateTossFromExplosion(__instance, thing);
                }
            }
            tmpThings.Clear();
        }
    }
   
     
    [HarmonyPatch(typeof(Thing))]
    public static class Thing_patches
    {

        [HarmonyPatch(typeof(Thing), "Destroy")]
        [HarmonyPrefix]
        public static bool Destroy_patch(DestroyMode mode, Thing __instance)
        {
            if (__instance is Pawn) { return true; }

            //TKS_Ragdoll.DebugMessage(__instance.ThingID + " running destroy prefix");
            //one comp lookup - this runs for every thing destroyed or despawned
            CompTossable tossable = __instance.TryGetComp<CompTossable>();
            if (tossable != null && tossable.tossing)
            {
                tossable.StopToss();
            }

            return true;
        }

        [HarmonyPatch(typeof(Thing), "DeSpawn")]
        [HarmonyPrefix]
        public static bool DeSpawn_prefix(DestroyMode mode, Thing __instance)
        {
            //TKS_Ragdoll.DebugMessage(__instance.ThingID + " running despawn prefix");
            if (__instance is Pawn) { return true; }

            //one comp lookup - this runs for every thing destroyed or despawned
            CompTossable tossable = __instance.TryGetComp<CompTossable>();
            if (tossable != null && tossable.tossing)
            {
                tossable.StopToss();
            }

            return true;
        }

#if v1_4
        [HarmonyPatch(typeof(Thing), "Draw")]
        [HarmonyPrefix]
        public static bool Draw_patch(Thing __instance)
        {
            if (__instance is Pawn)
            {
                return true;
            }

            //one comp lookup - this runs for every drawn thing, every frame
            CompTossable tossable = __instance.TryGetComp<CompTossable>();
            if (tossable != null && tossable.tossing)
            {
                //TKS_Ragdoll.DebugMessage("overriding draw funciton for "+__instance.ThingID+" due to toss");

                __instance.DrawAt(tossable.tweenPoint);
                return false;                
            }

            return true;
        }
#else
        [HarmonyPatch(typeof(Thing), "DrawAt")]
        [HarmonyPrefix]
        public static bool DrawAt_patch(Thing __instance, Vector3 drawLoc, bool flip)
        {
            if (__instance is Pawn)
            {
                return true;
            }

            //one comp lookup - this runs for every drawn thing, every frame
            CompTossable tossable = __instance.TryGetComp<CompTossable>();
            if (tossable != null && tossable.tossing)
            {
                //TKS_Ragdoll.DebugMessage("overriding draw funciton for "+__instance.ThingID+" due to toss");

                __instance.Graphic.Draw(tossable.tweenPoint, flip ? __instance.Rotation.Opposite : __instance.Rotation, __instance, 0f);
                SilhouetteUtility.DrawGraphicSilhouette(__instance, tossable.tweenPoint);

                return false;
            }

            return true;
        }
#endif
        [HarmonyPatch(typeof(Thing), "Kill")]
        [HarmonyPrefix]
        public static bool Kill_prefix(Thing __instance)
        {
            //TKS_Ragdoll.DebugMessage(__instance.ThingID + " running kill prefix");
            CompTossable tossable = __instance.TryGetComp<CompTossable>();
            if (tossable != null && tossable.tossing)
            {
                //dont let tossing things die (add option or something)
                //__instance.HitPoints = 1;
                //return false;
                tossable.StopToss(true);
            }

            return true;
        }
    }
    
    [HarmonyPatch(typeof(Verb_MeleeAttackDamage))]
    public static class Verb_MeleeAttackDamage_patches
    {
        [HarmonyPatch(typeof(Verb_MeleeAttackDamage), "ApplyMeleeDamageToTarget")]
        [HarmonyPostfix]
        public static void ApplyMeleeDamage_Postfix(LocalTargetInfo target, Verb_MeleeAttackDamage __instance)
        {
            //TKS_Ragdoll.DebugMessage("ApplyMeleeDamage postfix firing");

            if (__instance.EquipmentSource == null)
            {
                return;
            }

            Thing hitThing = (Thing)target;

            if (hitThing == null) { return; };

            TKS_Ragdoll.DebugMessage("melee hit on " + hitThing.ThingID);

            CompTossable tossable = hitThing.TryGetComp<CompTossable>();

            if (tossable == null) { return; }

            ThingWithComps equipment = __instance.EquipmentSource;
            ThingDef weaponDef = equipment.def;
            Pawn casterPawn = __instance.CasterPawn;

            TKS_Ragdoll.DebugMessage("pawn " + casterPawn.Name + " hits tossable " + hitThing.ThingID + " with " + equipment.def.defName);

            ModExtension_MeleeToss tosser = weaponDef.GetModExtension<ModExtension_MeleeToss>();

            if (tosser == null || tosser.tossMagnitude==0) { return; }

            //float impactAngle = Quaternion.FromToRotation(casterPawn.Position.ToVector3(), hitThing.Position.ToVector3()).eulerAngles[1]);

            tossable.CalculateTossFromMelee(tosser.tossMagnitude, hitThing, weaponDef, equipment);

        }
    }
    
    
    [HarmonyPatch(typeof(Bullet))]
    public static class Bullet_Patches
    {
        [HarmonyPatch(typeof(Bullet), "Impact")]
        [HarmonyPostfix]
        public static void Impact(Thing hitThing, bool blockedByShield, Bullet __instance)
        {
            if (hitThing == null) { return;  };

            CompTossable tossable = hitThing.TryGetComp<CompTossable>();

            if (tossable == null) { return; }

            ModExtension_BulletToss tossProperties = __instance.def.GetModExtension<ModExtension_BulletToss>();

            if (tossProperties == null) { return; }

            int tossDistance = tossProperties.tossMagnitude;
            float tossFalloff = tossProperties.tossFalloff;

            TKS_Ragdoll.DebugMessage(hitThing.ThingID + " hit with bullet, toss distance " + tossDistance.ToString()+", toss falloff "+tossFalloff.ToString());

            //float impactAngle = __instance.ExactRotation.eulerAngles.y;

            Thing launcher = __instance.Launcher;
            ThingDef weaponDef = __instance.EquipmentDef;

            tossable.CalculateTossFromBullet(tossDistance, tossFalloff, hitThing, weaponDef, launcher);

        }
    }

}
