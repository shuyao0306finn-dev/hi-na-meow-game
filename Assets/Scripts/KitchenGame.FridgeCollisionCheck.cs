using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace MeowKitchen
{
    public partial class KitchenGame
    {
        bool fridgeCollisionCheck;

        IEnumerator RunFridgeCollisionCheck()
        {
            System.IO.Directory.CreateDirectory(EvidenceDirectory);
            yield return new WaitForSecondsRealtime(1f);
            string error = null;
            try
            {
                var fridge = GameObject.Find("Artist kitchen scene").GetComponentsInChildren<Transform>().Single(t => t.name == "fridge_B");
                var mesh = fridge.GetComponent<MeshFilter>().sharedMesh.bounds;
                var body = fridge.GetComponentsInChildren<BoxCollider>().Single(c => !c.isTrigger);
                KitchenChecks.Require(Vector3.Distance(body.size, mesh.size) < .001f && Vector3.Distance(body.center, mesh.center) < .001f &&
                    body.transform.localPosition == Vector3.zero && body.transform.localScale == Vector3.one,
                    "fridge collision matches the current model instead of the old enlarged offset box");
                Vector3 forward = fridge.forward; forward.y = 0; forward.Normalize();
                Vector3 front = fridge.TransformPoint(mesh.center + Vector3.forward * mesh.extents.z);
                Vector3 start = front + forward * (controller.radius + .65f); start.y = world.SpawnPosition.y;
                Teleport(start); Physics.SyncTransforms();
                Vector3 before = world.cat.position;
                for (int i = 0; i < 10; i++) controller.Move(-forward * .04f);
                float walked = Vector3.Dot(before - world.cat.position, forward);
                KitchenChecks.Require(walked > .35f, "player can walk forward through the previously blocked empty approach area");
                for (int i = 0; i < 60; i++) controller.Move(-forward * .04f);
                float stopped = Vector3.Dot(world.cat.position - front, forward);
                KitchenChecks.Require(stopped >= controller.radius - .05f && stopped < controller.radius + .15f,
                    "fridge body still stops the player at the visible model surface");
                Debug.Log("FRIDGE_COLLISION_CHECK walked=" + walked + " stopped=" + stopped + " radius=" + controller.radius);
                AimAt(front + Vector3.up * .5f); MoveCamera(true);
            }
            catch (Exception exception) { error = exception.ToString(); Debug.LogException(exception); }
            if (error == null) yield return CaptureOpening("冰箱_贴近模型后的停止位置.png");
            FinishSmoke(error == null, error ?? "Fridge only: empty approach is walkable; visible body remains solid; collision bounds match current model.");
        }
    }
}
