using NaughtyAttributes;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
[Serializable]
public class Lesson
{
    public float difficulty;
    public float value;
    public Lesson(float diff, float val)
    {
        difficulty = diff;
        value = val;
    }
}

[Serializable]
public class ParamDifficultyCurve
{
    [ReadOnly] public AnimationCurve curve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    [ReadOnly] public float currentValue = 0;
    [ReadOnly] public float exponent = 1;
    [ReadOnly] public Lesson start;
    [ReadOnly] public Lesson end;
    [ReadOnly] bool roundResult;
    public ParamDifficultyCurve(Lesson Start, Lesson End, int numberOfLevels, float expo = 1, bool round = false)
    {
        exponent = expo;
        start = Start;
        end = End;
        roundResult = round;
        curve = Func(ValueAt, numberOfLevels);
    }
    public float SetValueAt(float difficulty)
    {
        currentValue = ValueAt(difficulty);
        return currentValue;
    }
    private float ValueAt(float difficulty)
    {
        if (difficulty < start.difficulty) return start.value;
        if (difficulty > end.difficulty) return end.value;
        float t = (difficulty - start.difficulty) / (end.difficulty - start.difficulty);
        float curvedT = Mathf.Pow(t,exponent);
        float val = start.value + curvedT * (end.value - start.value);
        return roundResult ? Mathf.Round(val) : val;
    }
    public AnimationCurve Func(Func<float, float> f, int samples = 60)
    {
        var c = new AnimationCurve();
        for (int i = 0; i <= samples; i++)
        {
            //basically just how far we are from the start to the end of the curve, 0 = start, 1 = end
            float t = i / (float)samples;
            float x = start.difficulty + t * (end.difficulty - start.difficulty);
            c.AddKey(x, f(x));
        }
        for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
        return c;
    }
}
