using System.Collections;
using System.Collections.Generic;
using Unity.Barracuda;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering;


/// <summary>
/// Counts collisions per episode for TensorBoard.
/// </summary>
public struct CollisionStats
{
    public int Boundary;
    public int Ground;
    public int Obstacle;
    public int Lethal;

    public void Reset() => Boundary = Ground = Obstacle = Lethal = 0;
}

/// <summary>
/// A drone agent that learns to fly to targets while avoiding obstacles.
/// The DroneController handles stabilization, so the policy only decides where to go.
/// </summary>
public class DroneAgent : Agent
{
    enum Hazard { None, Boundary, Obstacle, Ground }

    [Header("Enviorment settings")]
    [Tooltip("The local area the drone is training in")]
    [SerializeField] private TraningArea traningArea;
    [Tooltip("The taget the agent has to reach")]
    [SerializeField] private Transform target;
    [Tooltip("The Enviorment Controller for curriculums")]
    [SerializeField] private EnviormentController enviormentController;
    public bool visualizeHits = true;



    [Header(" ")]
    [Header("Agent settings")]
    [Tooltip("The standard spawn posistion of agent when an episode begins")]
    public Vector3 spawnPos = new Vector3(0, 50, 0);
    [Tooltip("The max speed the drone can move at")]
    public float maxSpeed = 10f;
    [Tooltip("Agent pelanty recived for spinning too much")]
    public float spinPenalty = 0.002f;
    [SerializeField] private float progressWeight = 1f;
    [Tooltip("Rigidbody of the agent")]
    public Rigidbody DroneRigidBody;
    [Tooltip("Whether this is training mode or gameplay mode")]
    public bool trainingMode;
    [Tooltip("Whether the drone can land on the ground or not")]
    public bool groundIsLava;
    [Tooltip("Drone's Current Velocity")]
    public float CurrentVelocity;
    [Tooltip("Drone's highest velocity")]
    public float HighestVelocity;
    [Tooltip("Reward for reaching the target")]
    public float reachReward = 1;
    [Tooltip("Penalty for terminating episode early")]
    public float terminalPenalty;





    [Header(" ")]
    [Header("Target-to-agent settings")]
    [Tooltip("The radius around the target the agent has to be within to get it")]
    public float reachRadius = 1f;

    [Header(" ")]
    [Tooltip("The drone controller that manages the drone's physics and movement.")]
    public DroneController droneController;





    #region Script vars
    [Tooltip("The previous distance between the agent and the target. Used for calculating progress reward")]
    float prevDist;
    [Tooltip("The distance between the drone and a newly placed taget. Used to normalize the progress reward")]
    float startDist;
    // True while touching a hazard (the short window bridges physics steps with no callback)
    bool InContact => Time.fixedTime - lastContactTime < 0.05f;


    [Tooltip("The max amount of time the drone can be in contact with another collider. Used to end the episode if the agent gets stuck")]
    private float maxContactTime = 50f;
    [Tooltip("Last time the contact time was measured. Used to compute if the agent is stuck or just glanced a hit on an obstacle or wall")]
    float lastContactTime;
    [Tooltip("Length of time the agent has been in contact with another collider for. If it reaches max contact time we end the episode.")]
    float contactTime;
    [Tooltip("Contact point between agent and other collider. Used to let the agent know the direction of contact")]
    Vector3 contactNormalWorld;
    [Tooltip("Agent's decisionPeriod. Used for computing contact time.")]
    float decisionPeriod;


    [Tooltip("Penalty scalar for impacts")]
    private float impactPenalty = 0.1f;
    [Tooltip("The speed of the agent in a collision between it and another collider. Used to compute the impact penalty")]
    private float impactSpeed = 0;
    [Tooltip("The speed at which the drone would start reciving damage from the impact.")]
    private float minDamageSpeed = 9f;
    [Tooltip("The speed at which the drone would become inoperable or destroyed from the impact")]
    private float lethalSpeed = 80f;
    
    
  

    [Tooltip("Whether the drone is currently flipped on the ground. If it is flipped we end the episode")]
    private bool flippedOnGround = false;


    [Tooltip("Tensorboard stats recorder instance")]
    StatsRecorder statsRecorder;
    [Tooltip("Data for the tensorboard. Mainly collisions")]
    CollisionStats collisionStats;




    static readonly int ColorId = Shader.PropertyToID("_BaseColor");
    static MaterialPropertyBlock mpb;


    //action variables for agent observation.
    [Tooltip("The agents pitch input")]
    private float pitchInput;
    [Tooltip("The agents roll input")]
    private float rollInput;
    [Tooltip("The agents yaw input")]
    private float yawInput;
    [Tooltip("The agents throttle input")]
    private float throttleInput;



    #endregion
















    #region Initialization
    /// <summary>
    /// Initializes the agent.
    /// </summary>
    public override void Initialize()
    {
        if (TryGetComponent(out DecisionRequester requester))
            decisionPeriod = requester.DecisionPeriod;

        DroneRigidBody = GetComponent<Rigidbody>();
        traningArea = GetComponentInParent<TraningArea>();
        enviormentController = GetComponentInParent<EnviormentController>();
        statsRecorder = Academy.Instance.StatsRecorder;

        enviormentController.UpdateDifficultyLevel();
        ApplyCurriculum();
        traningArea.ResetArea(spawnPos, target);

        if (!trainingMode)
            MaxStep = 0;

        collisionStats = new();
        collisionStats.Reset();
    }

    /// <summary>
    /// called every .02 seconds (50 times a second) to update physics and move the agent
    /// </summary>
    void FixedUpdate()
    {
        if (DroneRigidBody == null || droneController == null || traningArea == null)
            return;


        droneController.ApplyInputs(DroneRigidBody, pitchInput, rollInput, yawInput, throttleInput);

        CurrentVelocity = DroneRigidBody.velocity.magnitude;
        HighestVelocity = Mathf.Max(HighestVelocity, CurrentVelocity);

    }


    void LateUpdate()
    {
#if UNITY_EDITOR
        if (DroneRigidBody == null || droneController == null)
            return;

        droneController.DrawThrustDebug();
        //draw a line so i can see it observing the target in unity
        if (target != null)
            Debug.DrawLine(transform.position, target.position, Color.green);
#endif
    }
    #endregion






















    #region Episode logic
    /// <summary>
    /// Reset the enviorment and agent when a new episode begins
    /// </summary>
    public override void OnEpisodeBegin()
    {
        ReportStats();
        collisionStats.Reset();
        ResetContactState();

        enviormentController.UpdateDifficultyLevel();
        ApplyCurriculum();

        RespawnAgent();
        Physics.SyncTransforms();
        traningArea.ResetArea(spawnPos, target);
        Physics.SyncTransforms();
        ResetTargetProgress();
    }


    /// <summary>
    /// Respawns the agent to start a new episode
    /// </summary>
    public void RespawnAgent()
    {
        float maxTilt = enviormentController.spawnTilt.currentValue;

        pitchInput = rollInput = yawInput = throttleInput = 0f;
        transform.localPosition = spawnPos;
        DroneRigidBody.rotation = Quaternion.Euler(
            Random.Range(-maxTilt, maxTilt),
            Random.Range(0f, 360f),
            Random.Range(-maxTilt, maxTilt));
        DroneRigidBody.velocity = Vector3.zero;
        DroneRigidBody.angularVelocity = Vector3.zero;
        droneController.ResetController(DroneRigidBody);
    }



    void ApplyCurriculum()
    {
        progressWeight = enviormentController.progressWeight.currentValue;
        impactPenalty = enviormentController.impactPenalty.currentValue;
    }

    public void ResetTargetProgress()
    {
        startDist = Vector3.Distance(DroneRigidBody.position, target.position);
        prevDist = Mathf.Max(startDist, reachRadius);
    }
    void ResetContactState()
    {
        lastContactTime = -10f;
        contactTime = 0f;
        impactSpeed = 0f;
        flippedOnGround = false;
    }
    void ReportStats()
    {
        statsRecorder.Add("Boundary Collision", collisionStats.Boundary);
        statsRecorder.Add("Ground Collision", collisionStats.Ground);
        statsRecorder.Add("Obstacle Collision", collisionStats.Obstacle);
    }



    #endregion















    #region Collisions

    void OnCollisionEnter(Collision c)
    {
        RegisterContact(c, true);
    }
    void OnCollisionStay(Collision c)
    {
        RegisterContact(c, false);
    }

    Hazard Classify(Collider col)
    {
        if (col.CompareTag("boundary")) 
            return Hazard.Boundary;
        if (col.CompareTag("obstacle")) 
            return Hazard.Obstacle;
        if (groundIsLava && col.CompareTag("ground")) 
            return Hazard.Ground;
        return Hazard.None;
    }

    void RegisterContact(Collision c, bool isEnter)
    {
        Hazard hazard = Classify(c.collider);
        if (hazard == Hazard.None)
            return;

        ContactPoint contact = c.GetContact(0);

        lastContactTime = Time.fixedTime;
        contactNormalWorld = contact.normal;

        if (!trainingMode)
            return;

        //flipped on the ground is unrecoverable
        if (hazard == Hazard.Ground && transform.up.y < 0f)
            flippedOnGround = true;

        if (!isEnter)
            return;

        switch (hazard)
        {
            case Hazard.Boundary: 
                collisionStats.Boundary++; 
                break;
            case Hazard.Obstacle: 
                collisionStats.Obstacle++; 
                break;
            case Hazard.Ground: 
                collisionStats.Ground++; 
                break;
        }

        float speed = Mathf.Abs(Vector3.Dot(c.relativeVelocity, contact.normal));
        if (speed >= minDamageSpeed)
        {
            impactSpeed = Mathf.Max(impactSpeed, speed);
            if (impactSpeed >= lethalSpeed)
                collisionStats.Lethal++;
        }

        #if UNITY_EDITOR
        if (visualizeHits)
            FlashHit(c.collider, Color.red);
        #endif
    }

    void FlashHit(Collider col, Color color)
    {
        if (!col.TryGetComponent(out Renderer r))
            return;

        mpb ??= new MaterialPropertyBlock();
        r.GetPropertyBlock(mpb);
        mpb.SetColor(ColorId, color);
        r.SetPropertyBlock(mpb);
        StartCoroutine(ClearFlash(r, 0.3f));
    }

    IEnumerator ClearFlash(Renderer r, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (r != null)
            r.SetPropertyBlock(null);
    }

    #endregion










    #region Actions and rewards
    /// <summary>
    /// index 0: yaw, 1: roll, 2: pitch, 3: throttle
    /// </summary>
    public override void OnActionReceived(ActionBuffers actions)
    {
        var a = actions.ContinuousActions;
        yawInput = a[0];
        rollInput = a[1];
        pitchInput = a[2];
        throttleInput = a[3];

        // No rewards or episode rules outside training
        if (!trainingMode)
            return;

        float dist = Vector3.Distance(DroneRigidBody.position, target.position);
        RewardProgress(dist);

        if (dist < reachRadius)
        {
            AddReward(reachReward);
            traningArea.PlaceTarget(transform.localPosition, target, DroneRigidBody.velocity);
            ResetTargetProgress();
        }

        bool lethal = ApplyImpactPenalty();
        bool stuck = UpdateContactTimer();

        if (lethal || stuck || flippedOnGround)
        {
            AddReward(-terminalPenalty);
            EndEpisode();
        }
    }

    /// <summary>
    /// Progress reward normalized by the trip length, so reaching a target always pays progressWeight in total.
    /// </summary>
    void RewardProgress(float distance)
    {
        float eff = Mathf.Max(distance, reachRadius);
        float span = Mathf.Max(startDist - reachRadius, 0.01f);

        AddReward(progressWeight * (prevDist - eff) / span);
        prevDist = eff;
    }


    /// <summary>
    /// Applies damage for the strongest hit since the last decision.
    /// Returns true if the hit was lethal.
    /// </summary>
    bool ApplyImpactPenalty()
    {
        if (impactSpeed <= 0f)
            return false;

        float speed = impactSpeed;
        impactSpeed = 0f;

        if (speed > lethalSpeed)
            return true;

        //kinetic energy scales with speed squared, so mass cancels out of the normalization
        float damage = Mathf.InverseLerp(minDamageSpeed * minDamageSpeed, lethalSpeed * lethalSpeed, speed * speed) * 100f;
        AddReward(-impactPenalty * damage);
        return false;
    }

    /// <summary>
    /// Tracks continuous contact time. Returns true once the agent has been stuck too long.
    /// </summary>
    bool UpdateContactTimer()
    {
        if (!InContact)
        {
            contactTime = 0f;
            return false;
        }

        contactTime += Time.fixedDeltaTime * decisionPeriod;
        return contactTime > maxContactTime;
    }

    #endregion











    #region Observations

    /// <summary>
    /// 23 inputs in total. Only IMU-plausible values (plus contact and altitude) are observed, for sim-to-real.
    /// Ray sensors are added as components in the editor.
    /// </summary>
    public override void CollectObservations(VectorSensor sensor)
    {
        Vector3 toTarget = target.position - DroneRigidBody.position;
        float maxDistance = traningArea.AreaSize.magnitude;   

        sensor.AddObservation(toTarget.magnitude / maxDistance);   // 1  distance to target
        sensor.AddObservation(toTarget.normalized);                // 3  direction to target
        sensor.AddObservation(Vector3.Dot(transform.forward, toTarget.normalized));   // 1  facing the target

        sensor.AddObservation(transform.InverseTransformDirection(DroneRigidBody.velocity) / maxSpeed);   // 3  local velocity
        sensor.AddObservation(transform.InverseTransformDirection(Vector3.up));                           // 3  attitude

        sensor.AddObservation(InContact ? 1f : 0f);   // 1  touching something
        sensor.AddObservation(InContact ? transform.InverseTransformDirection(contactNormalWorld) : Vector3.zero);   // 3  direction away from it

        sensor.AddObservation(transform.localPosition.y / traningArea.AreaSize.y);   // 1  altitude

        Vector3 angularVelocity = transform.InverseTransformDirection(DroneRigidBody.angularVelocity);
        sensor.AddObservation(angularVelocity / DroneRigidBody.maxAngularVelocity);   // 3  rotation rates

        sensor.AddObservation(pitchInput);      // 4  previous inputs
        sensor.AddObservation(rollInput);
        sensor.AddObservation(yawInput);
        sensor.AddObservation(throttleInput);
    }


    #endregion





    #region Heuristic (keyboard)
    [ContextMenu("Reset Drone Agent")]
    public void ResetOption() => EndEpisode();

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        //create placeholder for moving and turning 
        float throttle = 0f;
        float roll = 0f;
        float pitch = 0f;
        float yaw = 0f;

        if (Input.GetKey(KeyCode.R))
        {
            EndEpisode();
            return;
        }

        //convert keyboard input into movement and turning
        //all values are between -1 and 1



        //foward backwards
        //We tilt the nose down to go forward. This means our pitch is negative.
        if (Input.GetKey(KeyCode.W))
        {
            pitch = 1;
        }
        //We tilt the nose up to go backward. This means our pitch is positive.
        else if (Input.GetKey(KeyCode.S))
        {
            pitch = -1;
        }



        //left right
        //We tilt the left side up to go right. This means our roll is positive
        if (Input.GetKey(KeyCode.D))
        {
            roll = -1;
        }
        //We tilt the left side down to go left. This means our roll is negative
        else if (Input.GetKey(KeyCode.A))
        {
            roll = 1;
        }



        //yaw rotate left right
        //Rotating clockwise increases yaw
        if (Input.GetKey(KeyCode.E))
        {
            yaw = 1f;
        }
        //rotating counterclockwise decrease yaw
        else if (Input.GetKey(KeyCode.Q))
        {
            yaw = -1f;
        }




        //up down
        if (Input.GetKey(KeyCode.Space))
        {
            throttle = 1;
        }
        else if (Input.GetKey(KeyCode.LeftShift))
        {
            throttle = -1;
        }


        //add 3 movement values to the actions
        actionsOut.ContinuousActions.Array[0] = yaw;
        actionsOut.ContinuousActions.Array[1] = roll;
        actionsOut.ContinuousActions.Array[2] = pitch;
        actionsOut.ContinuousActions.Array[3] = throttle;
    }

    #endregion
}



