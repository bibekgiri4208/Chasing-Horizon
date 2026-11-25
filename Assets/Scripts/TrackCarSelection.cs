using UnityEngine;

// Resolve the player's choice before any driving, effects or audio script starts.
[DefaultExecutionOrder(-10000)]
public sealed class TrackCarSelection : MonoBehaviour
{
    public GameObject redCoupe;
    public GameObject tofu86;

    private void Awake()
    {
        bool tofu = GarageChoice.Selected == GarageCar.Tofu86;
        GameObject chosen = tofu ? tofu86 : redCoupe;
        GameObject parked = tofu ? redCoupe : tofu86;
        parked.SetActive(false);
        chosen.SetActive(true);
    }
}
