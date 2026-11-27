using UnityEngine;

// Resolve the player's choice before any driving, effects or audio script starts.
[DefaultExecutionOrder(-10000)]
public sealed class TrackCarSelection : MonoBehaviour
{
    public GameObject redCoupe;
    public GameObject tofu86;
    public GameObject bmwM3;

    private void Awake()
    {
        GameObject chosen = GarageChoice.Selected switch
        {
            GarageCar.Tofu86 => tofu86,
            GarageCar.BmwM3 => bmwM3,
            _ => redCoupe
        };
        if (!chosen) chosen = redCoupe;
        if (redCoupe && redCoupe != chosen) redCoupe.SetActive(false);
        if (tofu86 && tofu86 != chosen) tofu86.SetActive(false);
        if (bmwM3 && bmwM3 != chosen) bmwM3.SetActive(false);
        if (chosen) chosen.SetActive(true);
    }
}
