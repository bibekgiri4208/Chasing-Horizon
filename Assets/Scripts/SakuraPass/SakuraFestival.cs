using System.Collections;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private IEnumerator SpringFestival(bool finish)
    {
        var root = new GameObject(finish ? "Spring Valley - finish and runoff" : "Sakura Meadow - grid").transform;
        root.SetParent(generated, false);
        var gate = SampleAtDistance(finish ? FinishDistance : TougeDownhillRun.StartDistance);
        root.SetPositionAndRotation(gate.position, Quaternion.LookRotation(gate.forward));
        var structures = RentMesh();
        var signs = RentMesh();
        var paint = RentMesh();
        structures.UsePanelUVs = true;
        try
        {
            if (finish)
            {
                FinishPaddock = root;
                tougePaddockOrigin = root.position;
                tougePaddockRotation = root.rotation;
                FinishStripe(paint);
                FinishPortal(root, structures, signs);
                SpectatorStand(root, structures, signs, -1);
                SpectatorStand(root, structures, signs, 1);
            }
            else
            {
                RoadMark(paint, 0, 0, 11.8f, .42f, PaddockPaper);
                RoadMark(paint, 0, -.45f, 11.8f, .11f, PaddockRed);
                RoadMark(paint, 0, -8, 3, .13f, PaddockPaper);
                for (int side = -1; side <= 1; side += 2)
                {
                    RoadMark(paint, side * 1.5f, -9.5f, .12f, 3, PaddockPaper);
                    var post = new Vector3(side * 6.3f, 2.32f, 0);
                    PadBox(structures, post, new Vector3(.39f, 4.64f, .39f), PaddockNavy);
                    PadCollider(root, "Start banner upright", post, new Vector3(.4f, 4.64f, .4f));
                    PadBox(structures, post + Vector3.down * 1.66f, new Vector3(.76f, 1.1f, .76f), PaddockRed);
                }
                Fascia(structures, Vector3.up * 4.32f, 13.7f, 1.24f, .32f, .21f, PaddockRed);
                Fascia(structures, Vector3.up * 4.32f, 12.5f, 1.04f, .36f, .17f, PaddockNavy);
                PaddockLabel(root, "SAKURA PASS   /   START", new Vector3(0, 4.32f, -.20f), new Vector2(12, 1), 8.6f);
            }
            PaddockFlags(root, structures);
            var crowd = new GameObject("Spring rally spectators").AddComponent<TougeFinishCrowd>();
            crowd.transform.SetParent(root, false);
            crowd.Initialize(PropMaterial, this, !finish);
            yield return null;

            for (int side = -1; side <= 1; side += 2)
            {
                float length = finish ? 31 : 25;
                float middle = finish ? 20.5f : -3.5f;
                var barrier = new Vector3(side * 6.38f, .56f, middle);
                PadCollider(root, "Grid concrete barrier", barrier, new Vector3(.48f, .86f, length));
                for (int i = 0; i < length; i++)
                {
                    Vector3 p = barrier + Vector3.forward * (i - (length - 1) * .5f);
                    PadBox(structures, p, new Vector3(.48f, .86f, .99f), (i / 2) % 2 == 0 ? PaddockPaper : PaddockRed);
                }
                PaddockCone(structures, new Vector3(side * 5.55f, .13f, finish ? 36 : 10));
                for (int bay = 0; bay < (finish ? 2 : 1); bay++)
                {
                    float z = finish ? 15 + bay * 8 : -5.4f;
                    int index = (finish ? 2 : 0) + bay * 2 + (side + 1) / 2;
                    var car = Instantiate(finishDisplayCars[index], root, false);
                    var display = car.GetComponent<TougeParkedCar>();
                    car.name = "Festival display - " + display.car;
                    car.transform.SetLocalPositionAndRotation(new Vector3(side * 9.35f, .15f + display.groundOffset, z),
                        Quaternion.Euler(0, -side * (finish ? 125 : 44), 0));
                    display.ConfigureDisplayRange();
                    car.SetActive(true);
                    yield return null;
                }
            }
            float boundary = finish ? 104.6f : -17.6f;
            var end = new Vector3(0, .72f, boundary);
            PadCollider(root, "End of asphalt", end, new Vector3(26, 1.2f, .45f));
            for (int i = 0; i < 13; i++)
                PadBox(structures, end + Vector3.right * (i * 2 - 12), new Vector3(1.99f, 1.2f, .45f),
                    i % 2 == 0 ? PaddockRed : PaddockPaper);
            foreach (var step in Steps(paint.BakeSteps("Race markings", root, paintMaterial, false, false))) yield return step;
            SetFlag(root.Find("Race markings"), "_FinishPaint", 1);
            foreach (var step in Steps(structures.BakeSteps("Race day", root, tougeMapleMaterial,
                maximumUploadVertices: 16380))) yield return step;
            SetFlag(root.Find("Race day"), "_PaddockInk", 1.3f);
            foreach (var step in Steps(signs.BakeSteps("Gate lights", root, InkMaterial, false, false))) yield return step;
            SetFlag(root.Find("Gate lights"), "_SceneUnlit", 1);
        }
        finally { ReturnMesh(paint); ReturnMesh(signs); ReturnMesh(structures); }
    }
}
