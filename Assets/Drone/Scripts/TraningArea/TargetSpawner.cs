using System.Collections;
using System.Collections.Generic;
using Unity.MLAgents;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;

public class TargetSpawner : MonoBehaviour
{
    public float clearRadius = 1f;
    [SerializeField] public LayerMask layerMask;
    public bool UseLocalTargetRange = false;
    public float TargetRange = 10f;
    public bool showChecks = false;
    /// <summary>
    /// Tries to place the target and blockers near the agent.
    /// </summary>
    public void PlaceTarget(Vector3 droneLocalPos,TraningArea traningArea, float targetRange, Transform target)
    {
        //Debug.Log("target being placed " + GetCumulativeReward() + "(time scale: " + Time.timeScale + ")");
        //tries to place the target 
        const int maxAttempts = 100;
        if(UseLocalTargetRange)
            targetRange = TargetRange;
        Vector3 a = traningArea.AreaSize / 2;
        for (int i = 0; i < maxAttempts; i++)
        {
            //How far within the given target range the target wil be placed from the agent.
            Vector3 o = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.5f, 0.5f), Random.Range(-1f, 1f)).normalized * Random.Range(2f, targetRange);

            //create the candidate position and check with the obstacle spawner if it is blocked.
            Vector3 candidate = droneLocalPos + o;
            //check if it is winthin the bounds of the enviorment
            if (!(candidate.x < a.x-5 && candidate.x > -a.x+5) || !(candidate.z < a.z-5 && candidate.z > -a.z+5) || !(candidate.y < traningArea.AreaSize.y-5 && candidate.y > 0+5))
                continue;

            if (!traningArea.IsBlocked(candidate, target.localScale, target.localRotation, layerMask, showChecks))
            {
                target.transform.localPosition = candidate;
                break;
            }
        }
    }
}
