using System;
using System.Collections.Generic;
using UnityEngine;

namespace NiniUI.Cookbook
{
    // Display DTOs only. The host owns orders, selection, pauses and all gameplay.
    [Serializable] public sealed class CookbookFilling { public string key; public int count = 1; }
    [Serializable] public sealed class CookbookOrderLine
    {
        public string orderLineId, recipeId;
        public bool delivered;
        // Explicit flag survives Unity JSON's conversion of null lists to empty lists.
        public bool hasTargetOverride;
        // A populated list also opts in. Empty without the flag uses the configured recipe.
        public List<CookbookFilling> targetFillings;
    }
    [Serializable] public sealed class CookbookSnapshot
    {
        public string runId, orderId, selectedOrderLineId;
        public List<CookbookOrderLine> lines = new List<CookbookOrderLine>();
    }
    [Serializable] public sealed class CookbookRequest
    {
        public string runId, orderId, orderLineId, recipeId;
        public CookbookRequest(string run, string order, string line, string recipe)
        { runId = run; orderId = order; orderLineId = line; recipeId = recipe; }
    }
    [Serializable] public sealed class CookbookRawBinding { public string key; public Sprite sprite; }
    [Serializable] public sealed class CookbookRawDefinition
    { public string key, rawName, iconSemanticKey, finalFillingName; }
    [Serializable] public sealed class CookbookStepDefinition
    { public string stepId, title, requirements; public string[] lines; }
    [Serializable] public sealed class CookbookFillingGroup
    { public string fillingKey, stepId, afterEach; public int repeatCount; }
    [Serializable] public sealed class CookbookRecipeDefinition
    { public string recipeId, displayName; public CookbookFillingGroup[] fillingGroups; }
    [Serializable] public sealed class CookbookDefinition
    {
        public int schemaVersion;
        public string emptyText, missingRecipeText;
        public CookbookLeftDefinition leftPage;
        public CookbookRightDefinition rightPage;
        public CookbookRawDefinition[] rawIcons;
        public CookbookStepDefinition[] steps;
        public CookbookRecipeDefinition[] recipes;
    }
    [Serializable] public sealed class CookbookLeftDefinition { public string tip; }
    [Serializable] public sealed class CookbookRightDefinition { public string fireTip, fireSafetyTip; }
    public sealed class CookbookStepView
    { public string id, title, body, keyHint; public int repeatIndex, repeatTotal; }
    public sealed class CookbookPlateView
    {
        public bool valid;
        public string title, missingReason;
        public readonly List<string> rawKeys = new List<string>();
        public readonly List<CookbookStepView> steps = new List<CookbookStepView>();
    }
}
