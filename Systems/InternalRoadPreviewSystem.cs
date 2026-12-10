using System;
using System.Collections.Generic;
using System.Diagnostics;
using Game;
using Game.Common;
using Game.Objects;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using UnityEngine.Scripting;

namespace ChangeInternalRoads.Systems
{
    public partial class InternalRoadPreviewSystem : GameSystemBase
    {
        private ToolSystem toolSystem;
        private PrefabSystem prefabSystem;
        private EntityQuery roadCourses;
        private EntityQuery objectDefinitions;

        // UpdateOwnerObject identifies an attachment host with the attached object's prefab.
        private readonly Dictionary<(Entity Original, Entity AttachedPrefab), Entity> previewEdges = new();
#if DEBUG
        private string lastDiagnostic;
        private int lastDiagnosticFrame;
#endif

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();
            toolSystem = World.GetOrCreateSystemManaged<ToolSystem>();
            prefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            roadCourses = GetEntityQuery(ComponentType.ReadOnly<Updated>(), ComponentType.ReadOnly<NetCourse>(),
                ComponentType.ReadOnly<OwnerDefinition>(), ComponentType.ReadOnly<CreationDefinition>());
            objectDefinitions = GetEntityQuery(ComponentType.ReadOnly<Updated>(), ComponentType.ReadOnly<ObjectDefinition>(),
                ComponentType.ReadWrite<CreationDefinition>());
            RequireForUpdate(roadCourses);
            RequireForUpdate(objectDefinitions);
        }

        [Preserve]
        protected override void OnUpdate()
        {
            if (!InternalRoadNativeToolPatchSystem.InternalRoadsEnabled ||
                toolSystem.activeTool is not NetToolSystem netTool || netTool.actualMode != NetToolSystem.Mode.Replace)
            {
                return;
            }

            try
            {
                if (netTool.prefab == null || !prefabSystem.TryGetEntity(netTool.prefab, out Entity targetPrefab))
                {
                    LogBatch("target-prefab-unresolved", Entity.Null, Entity.Null, Entity.Null, 0, 0);
                    return;
                }

                using var courses = roadCourses.ToComponentDataArray<CreationDefinition>(Allocator.Temp);
                CollectPreviewOwners(courses, targetPrefab, out Entity sampleEdge, out Entity sampleOwner);
                if (previewEdges.Count == 0)
                {
                    LogBatch("no-authorized-course", targetPrefab, sampleEdge, Entity.Null, courses.Length, 0);
                    return;
                }

                int cleared = 0;
                using var objects = objectDefinitions.ToEntityArray(Allocator.Temp);
                foreach (Entity entity in objects)
                {
                    var definition = EntityManager.GetComponentData<CreationDefinition>(entity);
                    CreationFlags expected = CreationFlags.Upgrade | CreationFlags.Parent;
                    if (definition.m_Attached != Entity.Null)
                    {
                        expected |= CreationFlags.Attach;
                    }

                    if (definition.m_Flags != expected || definition.m_Prefab != Entity.Null ||
                        !previewEdges.TryGetValue((definition.m_Original, definition.m_Attached), out Entity edge))
                    {
                        continue;
                    }

                    definition.m_Flags &= ~CreationFlags.Parent;
                    EntityManager.SetComponentData(entity, definition);
                    sampleOwner = definition.m_Original;
                    sampleEdge = edge;
                    cleared++;
                }

                LogBatch(cleared == 0 ? "no-matching-owner-definition" : "filtered", targetPrefab, sampleEdge, sampleOwner, courses.Length, cleared);
            }
            catch (Exception ex)
            {
                Enabled = false;
                Mod.LogException(ex, "[NativeTool.Preview] Disabled owner highlight filter for this world after an update failure");
            }
        }

        private void CollectPreviewOwners(NativeArray<CreationDefinition> courses, Entity targetPrefab, out Entity sampleEdge, out Entity sampleOwner)
        {
            previewEdges.Clear();
            sampleOwner = Entity.Null;
            sampleEdge = Entity.Null;
            foreach (var course in courses)
            {
                // UpdateSubNets also emits courses for siblings, without Align or a target prefab.
                if ((course.m_Flags & CreationFlags.Align) == 0 || course.m_Prefab == Entity.Null)
                {
                    continue;
                }

                if (sampleOwner == Entity.Null)
                {
                    sampleEdge = course.m_Original;
                }
                if (!InternalRoadNativeToolPatchSystem.TryGetPreviewOwner(course.m_Original, targetPrefab, out Entity owner) ||
                    !EntityManager.HasComponent<Owner>(course.m_Original) ||
                    EntityManager.GetComponentData<Owner>(course.m_Original).m_Owner != owner)
                {
                    continue;
                }

                sampleEdge = course.m_Original;
                sampleOwner = owner;
                previewEdges[(owner, Entity.Null)] = course.m_Original;
                if (EntityManager.HasComponent<Attachment>(owner) && EntityManager.HasComponent<PrefabRef>(owner))
                {
                    Entity host = EntityManager.GetComponentData<Attachment>(owner).m_Attached;
                    if (EntityManager.HasComponent<Game.Buildings.Building>(host) || EntityManager.HasComponent<Game.Buildings.Extension>(host))
                    {
                        Entity attachedPrefab = EntityManager.GetComponentData<PrefabRef>(owner).m_Prefab;
                        previewEdges[(host, attachedPrefab)] = course.m_Original;
                    }
                }
            }
        }

        [Conditional("DEBUG")]
        private void LogBatch(string reason, Entity target, Entity edge, Entity owner, int courses, int cleared)
        {
#if DEBUG
            string message = $"[NativeTool.Preview] {reason} target={target} edge={edge} owner={owner} courses={courses} cleared={cleared}.";
            int frame = UnityEngine.Time.frameCount;
            if (message != lastDiagnostic || frame - lastDiagnosticFrame >= 300)
            {
                lastDiagnostic = message;
                lastDiagnosticFrame = frame;
                Mod.LogDebugInfo(message);
            }
#endif
        }
    }
}
