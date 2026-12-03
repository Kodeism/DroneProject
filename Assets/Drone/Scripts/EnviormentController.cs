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
        currentDifficulty = Academy.Instance.EnvironmentParameters.GetWithDefault("Difficulty", 0f);
        UpdateParams(currentDifficulty);
        if (manuallySetDifficultyLevel == DifficultyLevel.easy)
        {
            targetRange.currentValue = 20f;
            randomness.currentValue = 0.4f;
            spawnTilt.currentValue = 35f;
            numberOfObstacles.currentValue = 0;
            obstacleRotation.currentValue = 0;
            obstacleHight.currentValue = 12;
            obstacleWidth.currentValue = 3;
        }
        if (manuallySetDifficultyLevel == DifficultyLevel.neutral)
        {
            targetRange.currentValue = 30f;
            randomness.currentValue = 1.0f;
            spawnTilt.currentValue = 60f;
            numberOfObstacles.currentValue = 1;
            obstacleRotation.currentValue = 30f;
            obstacleHight.currentValue = 24;
            obstacleWidth.currentValue = 6;
        }
        if (manuallySetDifficultyLevel == DifficultyLevel.medium)
        {
            targetRange.currentValue = 30f;
            randomness.currentValue = 1.0f;
            spawnTilt.currentValue = 60f;
            numberOfObstacles.currentValue = 2;
            obstacleRotation.currentValue = 60f;
            obstacleHight.currentValue = 36;
            obstacleWidth.currentValue = 9;
        }
         if (manuallySetDifficultyLevel == DifficultyLevel.hard)
        {
            targetRange.currentValue = 30f;
            randomness.currentValue = 1.0f;
            spawnTilt.currentValue = 60f;
            numberOfObstacles.currentValue = 4;
            obstacleRotation.currentValue = 90f;
        }
        if (manuallySetDifficultyLevel == DifficultyLevel.veryHard)
        {
            targetRange.currentValue = 30f;
            randomness.currentValue = 1.0f;
            spawnTilt.currentValue = 60f;
            numberOfObstacles.currentValue = 16;
            obstacleRotation.currentValue = 90f;
            obstacleHight.currentValue = 72;
            obstacleWidth.currentValue = 18;
        }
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
        spawnTilt =
            new ParamDifficultyCurve(new Lesson(0, 0), new Lesson(1, 60), levelsOfDifficulty, 1f);
        targetRange =
            new ParamDifficultyCurve(new Lesson(0, 4), new Lesson(1, 90), levelsOfDifficulty, 1f);
        spinPenalty =
            new ParamDifficultyCurve(new Lesson(1, 1), new Lesson(6, 1), levelsOfDifficulty, 1f);
        actionChangePenalty =
            new ParamDifficultyCurve(new Lesson(1, 1), new Lesson(6, 1), levelsOfDifficulty, 1f);
        progressWeight =
            new ParamDifficultyCurve(new Lesson(0, 1), new Lesson(1, 0), levelsOfDifficulty, 1f);
        impactPenalty =
            new ParamDifficultyCurve(new Lesson(0.001f, 1), new Lesson(0.01f, levelsOfDifficulty-1), levelsOfDifficulty, 1f);


        numberOfObstacles =
            new ParamDifficultyCurve(new Lesson(0, 0), new Lesson(1, 0), levelsOfDifficulty, 1f, true);
        numberOfWalls =
            new ParamDifficultyCurve(new Lesson(16, 0), new Lesson(26, 3), levelsOfDifficulty, 1f, true);
        numberOfPillars =
            new ParamDifficultyCurve(new Lesson(11, 0), new Lesson(26, 8), levelsOfDifficulty, 1f, true);
        numberOfHoledWalls =
            new ParamDifficultyCurve(new Lesson(20, 0), new Lesson(26, 3), levelsOfDifficulty, 1f, true);


        //obstacleRotation = 
        //    new ParamDifficultyCurve(new Lesson(1, 1), new Lesson(6, 1), levelsOfDifficulty, 1f);
        //obstacleHight = 
        //    new ParamDifficultyCurve(new Lesson(1, 1), new Lesson(6, 1), levelsOfDifficulty, 1f);
        //obstacleWidth = 
        //    new ParamDifficultyCurve(new Lesson(1, 1), new Lesson(6, 1), levelsOfDifficulty, 1f);
        maxPillarSize =
            new ParamDifficultyCurve(new Lesson(12, 10), new Lesson(22, 50), levelsOfDifficulty, 1f);
        maxWallSize =
            new ParamDifficultyCurve(new Lesson(17, 8), new Lesson(26, 30), levelsOfDifficulty, 1f);
        maxThickness =
            new ParamDifficultyCurve(new Lesson(17, 2), new Lesson(26, 10), levelsOfDifficulty, 1f);


        clearRangeObstacles =
            new ParamDifficultyCurve(new Lesson(13, 12), new Lesson(26, 3), levelsOfDifficulty, 1f);


        //the obstacle spawner doesnt despawn before spawning so it checks for space on the current obstacles
        //make it so the penalty of toching things is based on the speed of the crash
        //decrease reward for getting closer
        //reduce number of reward shaping things you are doing
        //missing the impact penalty


        //randomness = new ParamDifficultyCurve(new Lesson(1, 15), new Lesson(6, 1), levelsOfDifficulty, 1f);
    }
}
