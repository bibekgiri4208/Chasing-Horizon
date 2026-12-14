using UnityEngine;

// Resolve the player's choice before any driving, effects or audio script starts.
[DefaultExecutionOrder(-10000)]
public sealed class TrackCarSelection : MonoBehaviour
{
    public GameObject redCoupe;
    public GameObject tofu86;
    public GameObject bmwM3;
    public GameObject roadster;
    public GameObject lancerEvo;
    public GameObject skyline;

    private void Awake()
    {
        GameObject chosen = GarageChoice.Selected switch
        {
            GarageCar.Tofu86 => tofu86,
            GarageCar.BmwM3 => bmwM3,
            GarageCar.Roadster => roadster,
            GarageCar.LancerEvo => lancerEvo,
            GarageCar.Skyline => skyline,
            _ => redCoupe
        };
        if (!chosen) chosen = redCoupe;
        if (redCoupe && redCoupe != chosen) redCoupe.SetActive(false);
        if (tofu86 && tofu86 != chosen) tofu86.SetActive(false);
        if (bmwM3 && bmwM3 != chosen) bmwM3.SetActive(false);
        if (roadster && roadster != chosen) roadster.SetActive(false);
        if (lancerEvo && lancerEvo != chosen) lancerEvo.SetActive(false);
        if (skyline && skyline != chosen) skyline.SetActive(false);
        if (chosen)
        {
            var car = chosen == skyline ? GarageCar.Skyline : chosen == lancerEvo ? GarageCar.LancerEvo :
                chosen == roadster ? GarageCar.Roadster : chosen == bmwM3 ? GarageCar.BmwM3 :
                chosen == tofu86 ? GarageCar.Tofu86 : GarageCar.RedCoupe;
            // Fit the saved stance before a newly activated controller caches its wheels.
            GarageBodyKit.Apply(chosen.transform, car, GarageBodyKit.Get(car));
            chosen.SetActive(true);
            GarageLivery.Apply(chosen.transform, car, GarageLivery.Get(car));
        }
    }
}
