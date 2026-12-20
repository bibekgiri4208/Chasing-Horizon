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
    public GameObject syclone;
    public GameObject peugeot;
    public GameObject wrangler;
    public GameObject porsche911;
    public GameObject dodgeViper;

    private void Awake()
    {
        GameObject chosen = GarageChoice.Selected switch
        {
            GarageCar.Tofu86 => tofu86,
            GarageCar.BmwM3 => bmwM3,
            GarageCar.Roadster => roadster,
            GarageCar.LancerEvo => lancerEvo,
            GarageCar.Skyline => skyline,
            GarageCar.Syclone => syclone,
            GarageCar.Peugeot => peugeot,
            GarageCar.Wrangler => wrangler,
            GarageCar.Porsche911 => porsche911,
            GarageCar.DodgeViper => dodgeViper,
            _ => redCoupe
        };
        if (!chosen) chosen = redCoupe;
        if (redCoupe && redCoupe != chosen) redCoupe.SetActive(false);
        if (tofu86 && tofu86 != chosen) tofu86.SetActive(false);
        if (bmwM3 && bmwM3 != chosen) bmwM3.SetActive(false);
        if (roadster && roadster != chosen) roadster.SetActive(false);
        if (lancerEvo && lancerEvo != chosen) lancerEvo.SetActive(false);
        if (skyline && skyline != chosen) skyline.SetActive(false);
        if (syclone && syclone != chosen) syclone.SetActive(false);
        if (peugeot && peugeot != chosen) peugeot.SetActive(false);
        if (wrangler && wrangler != chosen) wrangler.SetActive(false);
        if (porsche911 && porsche911 != chosen) porsche911.SetActive(false);
        if (dodgeViper && dodgeViper != chosen) dodgeViper.SetActive(false);
        if (chosen)
        {
            var car = chosen == dodgeViper ? GarageCar.DodgeViper : chosen == porsche911 ? GarageCar.Porsche911 :
                chosen == wrangler ? GarageCar.Wrangler : chosen == peugeot ? GarageCar.Peugeot : chosen == syclone ? GarageCar.Syclone :
                chosen == skyline ? GarageCar.Skyline : chosen == lancerEvo ? GarageCar.LancerEvo :
                chosen == roadster ? GarageCar.Roadster : chosen == bmwM3 ? GarageCar.BmwM3 :
                chosen == tofu86 ? GarageCar.Tofu86 : GarageCar.RedCoupe;
            // Fit the saved stance before a newly activated controller caches its wheels.
            GarageBodyKit.Apply(chosen.transform, car, GarageBodyKit.Get(car));
            GarageWheels.Apply(chosen.transform, GarageWheels.Get(car));
            GarageTunes.Apply(chosen.transform, GarageTunes.Get(car));
            GarageEngines.Apply(chosen.transform, GarageEngines.Get(car));
            chosen.SetActive(true);
            GarageLivery.Apply(chosen.transform, car, GarageLivery.Get(car));
            GarageUnderglow.Apply(chosen.transform, GarageUnderglow.Get(car));
        }
    }
}
