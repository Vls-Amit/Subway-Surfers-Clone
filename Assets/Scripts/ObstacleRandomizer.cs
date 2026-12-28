using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Randomizes obstacle, ramp, and train lane layouts every run (and on track wrap)
/// while keeping every Train_ramp linked to its train and guaranteeing every slice
/// remains passable (never creating impossible 3-lane walls).
/// </summary>
public class ObstacleRandomizer : MonoBehaviour
{
    private static readonly float[] Lanes = { -2f, 0f, 2f };
    private static readonly int[][] LanePermutations =
    {
        new[] { 0, 1, 2 },
        new[] { 0, 2, 1 },
        new[] { 1, 0, 2 },
        new[] { 1, 2, 0 },
        new[] { 2, 0, 1 },
        new[] { 2, 1, 0 },
    };

    private static ObstacleRandomizer instance;

    private struct ItemData
    {
        public Transform transform;
        public float baseX;
        public float baseZ;
        public float minZ;
        public float maxZ;
        public int origLane;
        public bool isBlocker;
        public TrainController trainCtrl;
    }

    private readonly List<ItemData> items = new List<ItemData>();
    private readonly List<List<ItemData>> chunks = new List<List<ItemData>>();
    private bool initialized;

    private void Awake()
    {
        instance = this;
    }

    private void Start()
    {
        CollectItems();
        RandomizeLayout();
    }

    public static void RandomizeAll()
    {
        if (instance != null)
            instance.RandomizeLayout();
    }

    private void CollectItems()
    {
        if (initialized) return;
        initialized = true;
        items.Clear();

        Collider[] allCols = FindObjectsByType<Collider>(FindObjectsSortMode.None);
        HashSet<Transform> seen = new HashSet<Transform>();

        foreach (var col in allCols)
        {
            if (col == null || col.isTrigger) continue;

            Transform t = col.transform;
            // Climb to the highest target-tagged ancestor (e.g. Train_ramp/Collision -> Train_ramp)
            // so the visible mesh and its collider ALWAYS move together!
            while (t.parent != null && IsTargetTag(t.parent.tag))
                t = t.parent;

            if (!IsTargetTag(t.tag)) continue;
            if (!seen.Add(t)) continue;

            float z = t.position.z;
            if (z < 20f || z > 2200f) continue;

            Bounds b = col.bounds;
            int lane = NearestLaneIndex(t.position.x);
            bool isBlocker = t.CompareTag("Obstacle");

            items.Add(new ItemData
            {
                transform = t,
                baseX = t.position.x,
                baseZ = z,
                minZ = b.min.z,
                maxZ = b.max.z,
                origLane = lane,
                isBlocker = isBlocker,
                trainCtrl = t.GetComponent<TrainController>(),
            });
        }

        // Group overlapping Z-ranges into connected chunks so Train_ramp stays attached to its train
        items.Sort((a, b) => a.minZ.CompareTo(b.minZ));
        chunks.Clear();

        List<ItemData> current = null;
        float currentMaxZ = float.NegativeInfinity;

        foreach (var it in items)
        {
            if (current == null || it.minZ > currentMaxZ + 8f)
            {
                current = new List<ItemData> { it };
                chunks.Add(current);
                currentMaxZ = it.maxZ;
            }
            else
            {
                current.Add(it);
                if (it.maxZ > currentMaxZ)
                    currentMaxZ = it.maxZ;
            }
        }
    }

    public void RandomizeLayout()
    {
        if (!initialized) CollectItems();

        // Collect all standalone single-blocker positions to shuffle which blocker sits where
        List<ItemData> singleBlockers = new List<ItemData>();
        List<Vector3> blockerSlots = new List<Vector3>();

        foreach (var chunk in chunks)
        {
            int[] perm = LanePermutations[Random.Range(0, LanePermutations.Length)];
            bool chunkHasTrain = false;
            foreach (var it in chunk)
            {
                if (!it.isBlocker) { chunkHasTrain = true; break; }
            }

            foreach (var it in chunk)
            {
                if (it.transform == null) continue;

                // Re-enable any collider previously disabled by StumbleLow on wrap
                Collider col = it.transform.GetComponent<Collider>();
                if (col != null) col.enabled = true;

                int mappedLane = perm[it.origLane];
                float laneOffset = it.baseX - Lanes[it.origLane];
                float newX = Lanes[mappedLane] + laneOffset;
                Vector3 pos = it.transform.position;
                pos.x = newX;
                pos.z = it.baseZ;

                it.transform.position = pos;
                if (it.trainCtrl != null)
                    it.trainCtrl.SetStartPosition(pos);

                if (!chunkHasTrain && it.isBlocker)
                {
                    singleBlockers.Add(it);
                    blockerSlots.Add(pos);
                }
            }
        }

        // Fisher-Yates shuffle standalone blocker types across slots (jump vs roll vs standard)
        // so even the opening obstacles change type & lane every single run!
        for (int i = blockerSlots.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            Vector3 tmp = blockerSlots[i];
            blockerSlots[i] = blockerSlots[j];
            blockerSlots[j] = tmp;
        }

        for (int i = 0; i < singleBlockers.Count; i++)
        {
            var it = singleBlockers[i];
            if (it.transform == null) continue;
            Vector3 p = blockerSlots[i];
            p.y = it.transform.position.y;
            it.transform.position = p;
        }
    }

    private static bool IsTargetTag(string tag)
    {
        return tag == "Obstacle" || tag == "Train" || tag == "MovingTrain" || tag == "Ramp";
    }

    private static int NearestLaneIndex(float x)
    {
        int best = 0;
        float bestDist = Mathf.Abs(x - Lanes[0]);
        for (int i = 1; i < Lanes.Length; i++)
        {
            float d = Mathf.Abs(x - Lanes[i]);
            if (d < bestDist) { bestDist = d; best = i; }
        }
        return best;
    }
}
