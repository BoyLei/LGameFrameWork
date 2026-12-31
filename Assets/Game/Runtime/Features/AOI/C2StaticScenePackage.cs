using System;
using System.Collections.Generic;
using WorldSpatial.V1.Contracts;
using WorldSpatial.V1.Integration.StaticIngress;

namespace LGame.Game
{
    /// <summary>
    /// 静态场景烘焙数据的冷路径不可变输入快照；不负责烘焙或推断占格、原形和场景身份。
    /// </summary>
    public sealed class C2StaticScenePackage : IStaticSceneData
    {
        private readonly StaticEntity[] entities;
        private readonly BakedCell[][] occupiedCells;
        private readonly Position[][] originalVertices;
        private readonly int[][] originalTriangles;

        /// <summary>生产方提供的稳定场景 ID，允许核心合同中的零或负值；不是 SceneKey 的哈希。</summary>
        public long SceneId { get; }

        /// <summary>实际提供的静态实体数；空场景是合法输入。</summary>
        public int Count => entities.Length;

        /// <summary>生产方明确提供的世界网格和原形承诺；与宿主格宽是否匹配由真实 importer 判断。</summary>
        public StaticBakeManifest Manifest { get; }

        /// <summary>
        /// 仅在场景冷加载时完整复制真实输入；每个数组的行与 entities 顺序一致。
        /// </summary>
        /// <remarks>
        /// vertices 是世界坐标；没有 mesh 时须由生产方保证 BroadGeometry 就是实际解析原形。
        /// 不从 Bounds、模型或 Unity 场景反推占格；具体几何、格宽及三角索引的合法性仍走核心受理。
        /// </remarks>
        public C2StaticScenePackage(long sceneId, StaticEntity[] entities, BakedCell[][] occupiedCells,
            Position[][] originalVertices, int[][] originalTriangles, StaticBakeManifest manifest)
        {
            if (!manifest.IsValid)
            {
                throw new ArgumentException("A valid explicit static bake manifest is required.", nameof(manifest));
            }
            if (entities == null)
            {
                throw new ArgumentNullException(nameof(entities));
            }
            if (occupiedCells == null)
            {
                throw new ArgumentNullException(nameof(occupiedCells));
            }
            if (originalVertices == null)
            {
                throw new ArgumentNullException(nameof(originalVertices));
            }
            if (originalTriangles == null)
            {
                throw new ArgumentNullException(nameof(originalTriangles));
            }

            int count = entities.Length;
            if (occupiedCells.Length != count || originalVertices.Length != count || originalTriangles.Length != count)
            {
                throw new ArgumentException("Static bake rows must match the entity count.");
            }

            SceneId = sceneId;
            Manifest = manifest;
            this.entities = (StaticEntity[])entities.Clone();
            this.occupiedCells = new BakedCell[count][];
            this.originalVertices = new Position[count][];
            this.originalTriangles = new int[count][];
            var localIds = new HashSet<long>();

            for (int i = 0; i < count; i++)
            {
                if (!localIds.Add(this.entities[i].LocalId))
                {
                    throw new ArgumentException("Duplicate static local ID.", nameof(entities));
                }

                BakedCell[] cells = occupiedCells[i];
                Position[] vertices = originalVertices[i];
                int[] triangles = originalTriangles[i];
                if (cells == null || cells.Length == 0)
                {
                    throw new ArgumentException("Each static entity must supply actual occupied cells.", nameof(occupiedCells));
                }
                if (vertices == null || triangles == null || (vertices.Length == 0) != (triangles.Length == 0))
                {
                    throw new ArgumentException("Original mesh vertices and triangles must be supplied together.");
                }

                this.occupiedCells[i] = (BakedCell[])cells.Clone();
                this.originalVertices[i] = (Position[])vertices.Clone();
                this.originalTriangles[i] = (int[])triangles.Clone();
            }
        }

        /// <summary>读取冻结的场景实体及粗几何。</summary>
        public StaticEntity At(int index) => entities[index];

        /// <summary>读取生产方提供的真实烘焙占格；不进行重新计算。</summary>
        public ReadOnlySpan<BakedCell> OccupiedCells(int index) => occupiedCells[index];

        /// <summary>读取冻结的世界空间原始网格顶点。</summary>
        public ReadOnlySpan<Position> OriginalVertices(int index) => originalVertices[index];

        /// <summary>读取冻结的真实网格三角索引。</summary>
        public ReadOnlySpan<int> OriginalTriangles(int index) => originalTriangles[index];
    }
}
