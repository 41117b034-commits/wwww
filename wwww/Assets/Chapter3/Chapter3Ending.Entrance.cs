using UnityEngine;

public sealed partial class Chapter3Ending
{
    GameObject shelterBack;
    public bool EntrancePrepared=>monaBorrowed&&Mona&&shelterBack;
    public void PrepareEntrance(Chapter3SchoolController owner)
    {
        PrepareShelter(owner);
        if(!monaBorrowed)BorrowMona();
    }
    public void PrepareShelter(Chapter3SchoolController owner)
    {
        school=owner;
        if (shelterBack || !owner.stretcherCloth) return;
        Transform clearing = owner.stretcherCloth.parent.parent;
        Transform placed = clearing.Find("Forest rest shelter");
        if (placed) shelterBack = placed.gameObject;
        else
        {
            var shelter = Resources.Load<GameObject>("Chapter3/Forest rest shelter");
            if (shelter) shelterBack = Instantiate(shelter, clearing, false);
        }
    }
}
