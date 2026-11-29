using HarmonyLib;
using TF.State.Domain;
using TF.State.Domain.Models;
using TF.State.Domain.Models.Entity;
using TowerFall;

namespace TF.State.TowerFallExtensions
{
    public static class ModEntitiesExtensions
    {
        private static readonly AccessTools.FieldRef<Monocle.Entity, double> EntityActualDepth = AccessTools.FieldRefAccess<Monocle.Entity, double>("actualDepth");
        private static readonly AccessTools.FieldRef<Monocle.Layer, List<Monocle.Entity>> LayerToAdd = AccessTools.FieldRefAccess<Monocle.Layer, List<Monocle.Entity>>("toAdd");

        public static void AddModEntitiesState(this GameState gameState, Level level)
        {
            foreach (var events in ServiceCollections.ResolveAPIManager().GetEntityStateEvents())
            {
                var entries = LiveEntities(level, events.Owns)
                    .Select(entity => new ModEntityState { ActualDepth = ActualDepth(entity), Data = events.OnSaveState(entity) ?? [] })
                    .ToList();

                if (entries.Count > 0)
                {
                    gameState.Entities.ModEntities.Add(events.Key, entries);
                }
            }
        }

        public static void LoadModEntitiesState(this GameState gameState, Level level)
        {
            foreach (var events in ServiceCollections.ResolveAPIManager().GetEntityStateEvents())
            {
                List<ModEntityState> saved = null;
                gameState.Entities.ModEntities?.TryGetValue(events.Key, out saved);

                var live = LiveEntities(level, events.Owns);

                foreach (var toLoad in saved ?? [])
                {
                    var entity = live.FirstOrDefault(candidate => ActualDepth(candidate) == toLoad.ActualDepth);

                    if (entity == null && events.Create != null)
                    {
                        entity = events.Create();
                        level.Spawn(entity, toLoad.ActualDepth);
                    }

                    if (entity != null)
                    {
                        live.Remove(entity);
                        events.OnLoadState(entity, toLoad.Data ?? []);
                    }
                }

                if (events.Create != null)
                {
                    foreach (var extra in live)
                    {
                        level.RemoveEntity(extra);
                    }
                }
            }
        }

        private static List<Monocle.Entity> LiveEntities(Level level, Func<Monocle.Entity, bool> owns)
        {
            var layer = level.GetGameplayLayer();
            var toAdd = LayerToAdd(layer) ?? [];

            return layer.Entities.Concat(toAdd)
                .Where(entity => owns(entity) && !entity.MarkedForRemoval)
                .Distinct()
                .OrderBy(ActualDepth)
                .ToList();
        }

        private static double ActualDepth(Monocle.Entity entity)
        {
            return EntityActualDepth(entity);
        }
    }
}
