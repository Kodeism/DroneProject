using NaughtyAttributes;
using System.Collections;
using System.Collections.Generic;
using Unity.MLAgents;
using UnityEngine;

public enum DifficultyLevel
{
    none,
    easy,
    neutral,
    medium,
    hard,
    veryHard,
}

public class EnviormentController : MonoBehaviour
{
    //maybe make it into a data struct with a contructor instead of all of this repeated code
    public DifficultyLevel manuallySetDifficultyLevel = DifficultyLevel.none;
    [ReadOnly] public float currentDifficulty = 0;
    [ReadOnly] public int levelsOfDifficulty;

    [Header("Parameter Difficulty Curves")]
    public ParamDifficultyCurve targetRange;
    public ParamDifficultyCurve randomness;
    public ParamDifficultyCurve spawnTilt;
    public ParamDifficultyCurve numberOfObstacles;
    public ParamDifficultyCurve numberOfWalls;
    public ParamDifficultyCurve numberOfPillars;
    public ParamDifficultyCurve numberOfHoledWalls;
    public ParamDifficultyCurve obstacleRotation;
    public ParamDifficultyCurve obstacleHight;
    public ParamDifficultyCurve obstacleWidth;
    public ParamDifficultyCurve spinPenalty;
    public ParamDifficultyCurve actionChangePenalty;
    public ParamDifficultyCurve maxPillarSize;
    public ParamDifficultyCurve maxWallSize;
    public ParamDifficultyCurve maxThickness;
    public ParamDifficultyCurve clearRangeObstacles;
    public ParamDifficultyCurve progressWeight;
    public ParamDifficultyCurve impactPenalty;
    public void Awake()
    {
        levelsOfDifficulty = (int)Academy.Instance.EnvironmentParameters.GetWithDefault("levelsOfDifficulty", 60f);
        InitializeParams();
    }

    public void UpdateDifficultyLevel()
    {
        currentDifficulty = manuallySetDifficultyLevel switch
        {
            DifficultyLevel.easy => 0.0f,
            DifficultyLevel.neutral => 0.25f,
            DifficultyLevel.medium => 0.5f,
            DifficultyLevel.hard => 0.75f,
            DifficultyLevel.veryHard => 1.0f,
            _ => Academy.Instance.EnvironmentParameters.GetWithDefault("Difficulty", 0f)
        };
        UpdateParams(currentDifficulty);
    }
    private void UpdateParams(float difficulty)
    {
        progressWeight.SetValueAt(difficulty);
        targetRange.SetValueAt(difficulty);
        spawnTilt.SetValueAt(difficulty);
        numberOfObstacles.SetValueAt(difficulty);
        numberOfWalls.SetValueAt(difficulty);
        numberOfPillars.SetValueAt(difficulty);
        numberOfHoledWalls.SetValueAt(difficulty);
        //ObstacleRotation = obstacleRotation.SetValueAt(difficulty);
        //ObstacleHight = obstacleHight.SetValueAt(difficulty);
        //ObstacleWidth = obstacleWidth.SetValueAt(difficulty);
        spinPenalty.SetValueAt(difficulty);
        actionChangePenalty.SetValueAt(difficulty);
        maxPillarSize.SetValueAt(difficulty);
        maxWallSize.SetValueAt(difficulty);
        maxThickness.SetValueAt(difficulty);
        clearRangeObstacles.SetValueAt(difficulty);
        impactPenalty.SetValueAt(difficulty);

        //Randomness = randomness.SetValueAt(difficulty);

    }
    private void InitializeParams()
    {
        //level 0
        spawnTilt =
            new ParamDifficultyCurve(new Lesson(0, 0), new Lesson(0.5f, 60), levelsOfDifficulty, 1f);
        targetRange =
            new ParamDifficultyCurve(new Lesson(0, 4), new Lesson(0.5f, 90), levelsOfDifficulty, 1f);
        progressWeight =
            new ParamDifficultyCurve(new Lesson(0, 1), new Lesson(0.5f, 0), levelsOfDifficulty, 1f);
        impactPenalty =
            new ParamDifficultyCurve(new Lesson(0, 0.001f), new Lesson(levelsOfDifficulty - 1, 0.01f), levelsOfDifficulty, 1f);

        //level 1
        numberOfWalls =
            new ParamDifficultyCurve(new Lesson(0.1f, 0), new Lesson(1, 5), levelsOfDifficulty, 1f, true);
        maxWallSize =
            new ParamDifficultyCurve(new Lesson(0.1f, 8), new Lesson(1, 30), levelsOfDifficulty, 1f);
        maxThickness =
            new ParamDifficultyCurve(new Lesson(0.1f, 2), new Lesson(1, 10), levelsOfDifficulty, 1f);
        clearRangeObstacles =
            new ParamDifficultyCurve(new Lesson(0.1f, 50), new Lesson(1, 20), levelsOfDifficulty, 1f);

        //level 2
        numberOfPillars =
            new ParamDifficultyCurve(new Lesson(0.1f, 0), new Lesson(1, 8), levelsOfDifficulty, 1f, true);
        maxPillarSize =
            new ParamDifficultyCurve(new Lesson(0.1f, 10), new Lesson(1, 50), levelsOfDifficulty, 1f);

        //level 3
        numberOfHoledWalls =
            new ParamDifficultyCurve(new Lesson(0.1f, 0), new Lesson(1, 3), levelsOfDifficulty, 1f, true);










        //obstacleRotation = 
        //    new ParamDifficultyCurve(new Lesson(1, 1), new Lesson(6, 1), levelsOfDifficulty, 1f);
        //obstacleHight = 
        //    new ParamDifficultyCurve(new Lesson(1, 1), new Lesson(6, 1), levelsOfDifficulty, 1f);
        //obstacleWidth = 
        //    new ParamDifficultyCurve(new Lesson(1, 1), new Lesson(6, 1), levelsOfDifficulty, 1f);





        //spinPenalty =
        //    new ParamDifficultyCurve(new Lesson(0, 0), new Lesson(0, 0), levelsOfDifficulty, 1f);
        //actionChangePenalty =
        //    new ParamDifficultyCurve(new Lesson(1, 1), new Lesson(6, 1), levelsOfDifficulty, 1f);
        numberOfObstacles =
            new ParamDifficultyCurve(new Lesson(0, 0), new Lesson(1, 0), levelsOfDifficulty, 1f, true);



        //the obstacle spawner doesnt despawn before spawning so it checks for space on the current obstacles
        //make it so the penalty of toching things is based on the speed of the crash
        //decrease reward for getting closer
        //reduce number of reward shaping things you are doing
        //missing the impact penalty


        //randomness = new ParamDifficultyCurve(new Lesson(1, 15), new Lesson(6, 1), levelsOfDifficulty, 1f);
    }
}
