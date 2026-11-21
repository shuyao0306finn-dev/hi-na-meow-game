using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MeowKitchen
{
    /// <summary>Queries the delivered meshes without adding furniture collisions to the player scene.</summary>
    sealed class KitchenCountertops : IDisposable
    {
        const int TableLayer = 0;
        const int GroundLayer = 1;
        const int FixtureLayer = 2;
        const int FlatFixtureLayer = 3;
        const int AllGeometry = (1 << TableLayer) | (1 << GroundLayer) | (1 << FixtureLayer) | (1 << FlatFixtureLayer);
        readonly Scene scene;
        readonly PhysicsScene physics;
        readonly Collider[] obstacles = new Collider[1];
        internal string FitDiagnostic { get; private set; }

        public KitchenCountertops(Transform room)
        {
            scene = SceneManager.CreateScene("Kitchen placement geometry " + room.GetInstanceID(), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physics = scene.GetPhysicsScene();
            foreach (Transform asset in room)
            foreach (MeshFilter mesh in asset.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = mesh.GetComponent<MeshRenderer>();
                if (!renderer || !renderer.enabled || !mesh.sharedMesh) continue;
                var query = new GameObject(asset.name);
                SceneManager.MoveGameObjectToScene(query, scene);
                query.layer = Classify(asset.name, renderer.bounds);
                query.transform.SetPositionAndRotation(mesh.transform.position, mesh.transform.rotation);
                Vector3 scale = mesh.transform.lossyScale;
                if (mesh.sharedMesh.isReadable)
                {
                    query.transform.localScale = scale;
                    query.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
                }
                else
                {
                    query.transform.localScale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                    BoxCollider box = query.AddComponent<BoxCollider>();
                    box.center = Vector3.Scale(mesh.sharedMesh.bounds.center, new Vector3(Mathf.Sign(scale.x), Mathf.Sign(scale.y), Mathf.Sign(scale.z)));
                    box.size = Vector3.Max(mesh.sharedMesh.bounds.size, Vector3.one * .002f);
                }
            }
        }

        static int Classify(string name, Bounds bounds)
        {
            if (name == "floor" || name.StartsWith("floor (") ||
                (name.StartsWith("carpet") && bounds.max.y < .13f)) return GroundLayer;
            if (name == "cuttingboard" || name == "knife" || name.StartsWith("knife (")) return FlatFixtureLayer;
            if (name.StartsWith("kitchencounter_") || name.StartsWith("kitchentable_A_") ||
                name.StartsWith("table_carpet") ||
                ((name == "table" || name.StartsWith("table (")) && bounds.max.y > .34f && bounds.max.y < 1.04f &&
                    bounds.size.x > .25f && bounds.size.z > .25f)) return TableLayer;
            return FixtureLayer;
        }

        public bool Trace(Ray ray, out RaycastHit hit) => physics.Raycast(ray.origin, ray.direction, out hit, 9f, AllGeometry);
        public static bool IsTable(RaycastHit hit) => hit.collider.gameObject.layer == TableLayer && hit.normal.y >= .92f && hit.point.y > .30f;
        public static bool IsGround(RaycastHit hit) => hit.collider.gameObject.layer == GroundLayer && hit.normal.y >= .92f;

        public bool Fits(Vector3 point, bool onTable, Bounds contact, Bounds body, bool roundBowl, out string reason)
        {
            FitDiagnostic = null;
            int supportLayer = onTable ? TableLayer : GroundLayer;
            // Test beneath the base. Handles and the upper rim can extend beyond this contact area.
            for (int i = 0; i < 5; i++)
            {
                Vector3 sample = point;
                if (i == 1 || i == 2) sample.x += contact.extents.x * (i == 1 ? -.65f : .65f);
                if (i == 3 || i == 4) sample.z += contact.extents.z * (i == 3 ? -.65f : .65f);
                if (!physics.Raycast(sample + Vector3.up * .04f, Vector3.down, out RaycastHit hit, .079f, 1 << supportLayer) ||
                    !(onTable ? IsTable(hit) : IsGround(hit))) {
                    reason = "落点太靠近边缘，物件放不稳。";
                    FitDiagnostic = "support " + (hit.collider ? hit.collider.name : "none") + " y=" + sample.y;
                    return false;
                }
            }

            bool baseBlocked = TouchesFixture(contact, onTable, true);
            bool clear = !baseBlocked && !(roundBowl ? RoundBodyTouchesFixture(body, onTable) : TouchesFixture(body, onTable));
            reason = clear ? null : "这里会碰到固定物件。";
            if (!clear) FitDiagnostic = (baseBlocked ? "base " : "body ") + obstacles[0].name;
            return clear;
        }

        bool RoundBodyTouchesFixture(Bounds body, bool onTable)
        {
            // A round bowl does not occupy the four corners of its renderer bounds.
            Bounds strip = body;
            strip.size = Vector3.Scale(body.size, new Vector3(.63f, 1f, 1f));
            if (TouchesFixture(strip, onTable, false)) return true;
            strip.size = Vector3.Scale(body.size, new Vector3(1f, 1f, .63f));
            return TouchesFixture(strip, onTable, false);
        }

        bool TouchesFixture(Bounds volume, bool onTable, bool includeFlatFixtures = true) => physics.OverlapBox(volume.center,
            volume.extents, obstacles, Quaternion.identity,
            (1 << FixtureLayer) | (onTable ? 0 : 1 << TableLayer) | (includeFlatFixtures ? 1 << FlatFixtureLayer : 0),
            QueryTriggerInteraction.Ignore) != 0;

        public void Dispose()
        {
            if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        }
    }
}
