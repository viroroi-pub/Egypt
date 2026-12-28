using NUnit.Framework.Constraints;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.PlayerLoop;

/// <summary>
/// Defines the type of ramp construction method to be used.
/// </summary>
public enum RampMethodType
{
    /// <summary>
    /// A straight ramp approaching one face of the pyramid. Arnold (1981), Lehner (1997)
    /// </summary>
    Straight,
    /// <summary>
    /// A spiral ramp that wraps around the pyramid.
    /// </summary>
    Spiral,
    /// <summary>
    /// A ramp built inside the body of the pyramid (Houdin).
    /// </summary>
    Internal,
    /// <summary>
    /// Ramps integrated into the main axis or edges of the pyramid structure.
    /// </summary>
    Integrated,
    /// <summary>
    /// Stephen Feasible Ramp
    /// </summary>
    Feasible,
    /// <summary>
    /// Stephen Spured Ramp
    /// </summary>
    Spurred,
    /// <summary>
    /// Zig-zag Ramps 
    /// </summary>
    ZigZag,
    /// <summary>
    /// Mark Lehner's wrapper ramp method 
    /// </summary>
    Lehner
}

// Defines the pyramid types for the dropdown menu in the Inspector.
public enum PyramidType
{
    Default, // Uses the manual values from the Inspector.
    Khufu,
    Khafre,
    Menkaure,
    Bent_bottom,    // Sneferu's Bent Pyramid Bottom
    Bent_top,    // Sneferu's Bent Pyramid 
    Red      // Sneferu's Red Pyramid.
}

// Defines the pyramid algorithm headway for the dropdown menu in the Inspector.
public enum PyramidHeadwayType
{
    Single_Ramp,
    Double_Ramp,
    Four_Ramp,
    Adaptative
}

// Defines the camera position face
public enum CameraPositionFace
{
    Default,
    NorthFace,
    EastFace,
    SouthFace,
    WestFace,
    Zenit,
    InfrontRamp
}

// Defines the camera position face
public enum RampPositionFace
{
    NorthFace,
    EastFace,
    SouthFace,
    WestFace
}

/// <summary>
/// Helper class to compare GameObjects based on their Y position in descending order.
/// This is necessary for the BinarySearch method to work correctly.
/// </summary>
public class GameObjectYComparer : IComparer<GameObject>
{
    public int Compare(GameObject a, GameObject b)
    {
        if (a == null && b == null) return 0;
        if (a == null) return 1;
        if (b == null) return -1;

        // Use CompareTo for robust comparison and sort in descending order (highest first).
        return b.transform.position.y.CompareTo(a.transform.position.y);
    }
}

/// <summary>
/// Data structure for storing turning points (iterations)
/// del modelo IER.
/// </summary>
public struct TurningPoint
{
    public int Iteration; // iteration (1, 2, 3...)
    public float Height;  // height in meters
    public int Course;    // Course (row) number
    public int Blocks; // Course blocks number

    public TurningPoint(int iteration, float height, int course, int blocks)
    {
        Iteration = iteration;
        Height = height;
        Course = course;
        Blocks = blocks;
    }

    public override string ToString()
    {
        return $"Turn {Iteration}: Height {Height:F2} m (Course {Course}, blocks {Blocks})";
    }
}

/// <summary>
/// Structure to return the results of the previous ramp calculation.
// </summary>
public struct RampTargetMetrics
{
    public Vector3 Position; // The central position of the ramp in the 3D world
    public float Height; // The exact height of the ramp's ground at that point
    public int FaceIndex; // 0=North, 1=West, 2=South, 3=East
    public string FaceName; // Human-readable name of the face
    public bool IsValid; // If the calculation was successful (the row exists)
    public int Level;    // level of iteration IER
}

// Defines the granite pullers to draw
public enum DrawGranitePullers
{
    pullers10t,
    pullers40t,
    pullers50t,
    pullers60t,
    pullers70t,
    pullers80t,
    pullersmean
}

/// <summary>
/// Stores edge segment metrics for each pyramid iteration.
/// </summary>
public struct IterationEdgeMetrics
{
    public int iterationIndex;
    public float minHeight;
    public float maxHeight;
    public float edgeSegmentLength;
    public Vector3 sampleCornerPoint3D;
    public float ratioToTotalEdge;
    public float progressionRatio;
    public float levelVolume;          
    public float cumulativeVolume;     
    public float volumePercentage;     
    public float cumulativePercentage; 
    public float estimatedMassTons;

    public override string ToString()
    {
        string progStr = (progressionRatio > 0f) ? $"{progressionRatio:F3}" : "N/A (Base)";
        return $"Iter {iterationIndex} | Heights: {minHeight:F2}m -> {maxHeight:F2}m | Segment: {edgeSegmentLength:F2}m | Prog: {progStr} | Ratio to Full: {ratioToTotalEdge:P2} | Vol: {levelVolume:N0} m³ ({volumePercentage:F2}%) | Cum Vol: {cumulativePercentage:F2}% | Mass: {estimatedMassTons:N0} t | Corner: {sampleCornerPoint3D}";
    }
}

public class GeneratePyramid : MonoBehaviour
{
    public RampMethodType rampMethod = RampMethodType.Integrated;
    // --- Pyramid and Ramp Geometry ---
    /// <summary>
    /// Select a predefined pyramid type to automatically set its dimensions.
    /// </summary>
    public PyramidType selectedPyramid = PyramidType.Default;
    /// <summary>
    /// The size of the pyramid's base in meters.
    /// </summary>
    public float BaseSize = 230;
    /// <summary>
    /// The total height of the pyramid in meters. 147m is the height of the Great Pyramid of Khufu.
    /// </summary>
    public float Height = 147; // 147 is the height of the pyramid of Khufu
    /// <summary>
    /// The inclination angle of the pyramid's faces in degrees.
    /// </summary>
    public float PyramidInclination = 51.84f;
    [Tooltip("Use the effective pyramid slope derived from the rounded construction height.")]
    public bool useEffectivePyramidInclination = false;
    /// <summary>
    /// The inclination angle of the construction ramp in degrees.
    /// </summary>
    public float RampInclination = 7;
    /// </summary>
    /// block average height in meters.
    public float blockheight = 0.71f;
    /// </summary>
    /// block average wide in meters.
    public float blockwide = 1.27f;
    /// <summary>
    /// The width of the path or ramp.
    public float PathWide = 0;
    /// <summary>
    /// The separation of the path from the pyramid's edge.
    /// </summary>
    public float PathSeparation = 0;
    /// <summary>
    /// The height of the ramp's passage in block units.
    /// </summary>
    public int holeHeight = 6;
    /// <summary>
    /// The width of the ramp's passage in block units.
    /// </summary>
    public int holeWide = 3;
    /// <summary>
    /// Lateral block offset from each edge at the start and end of the ramp (meters).
    /// </summary>
    public float rampBlockOffset = 0.0f;
    /// </summary>
    /// <summary>
    /// The separation between individual blocks for visual clarity.
    /// </summary>
    public float blockSeparation = 0.0f; // separation between blocks
    /// <summary>
    /// Used setback for the width of the path or ramp.
    /// </summary>
    public bool setback = false;
    /// <summary>
    /// SideSloped, for straight and spiral rmaps
    /// </summary>
    public float SideSlopeAngle = 30.0f;
    /// <summary>
    /// SetBack Straight Ramp Arnold
    /// </summary>
    public bool SetBackStraightRamp = false;
    /// <summary>
    /// Percentage positicion Straight Ramp relative to the pyramid base
    /// </summary>
    public float percentageStraightRampPosition = 0.0f;
    /// <summary>
    /// MaxHeight Straight Ramp 
    /// </summary>
    public float MaxHeightStraightRamp = 10000;
    /// <summary>
    /// The inclination angle of the construction straight ramp in degrees.
    /// </summary>
    public float StraightRampInclination = 7;
    /// <summary>
    /// The inclination angle of the construction ramp in degrees.
    /// </summary>
    public bool useStraightRampInclination = false;
    /// <summary>
    /// The rotation angle of the construction ramp in degrees.
    /// </summary>
    public float StraightRampYawAngle = 0.0f;
    /// <summary>
    /// spiral/internal ramp separation in block units.
    /// </summary>    
    public int spiralRampSeparation = 2;
    [Tooltip("Reserve one of four external spiral ramps for empty sledges.")]
    public bool useDunhamReturnRamp = false;
    [Tooltip("Fit external spiral turns to a 1:8 grade using whole courses.")]
    public bool useDunhamGrade = false;
    [Min(0f)]
    [Tooltip("Horizontal offset in metres from the pyramid face to the ZigZag ramp centreline at the same elevation.")]
    public float zigZagOffsetMetres = 3.405f;
    [Min(0f)]
    [Tooltip("Length of each ZigZag landing arm along the pyramid faces in metres. Set to zero to hide landings.")]
    public float zigZagLandingSize = 7.62f;
    [Min(0f)]
    [Tooltip("Vertical thickness of the compacted wearing layer on ramps and landings, in metres.")]
    public float zigSurfaceThickness = 0.15f;
    [Min(0f)]
    [Tooltip("Overall sledge width in metres for ZigZag turning clearance analysis.")]
    public float zigSledgeWidth = 1.27f;
    [Tooltip("Limit ZigZag throughput to one team on each landing at a time.")]
    public bool useZigTurnHeadway = false;
    [Range(0.1f, 1f)]
    [Tooltip("Fraction of normal hauling speed during ZigZag turns.")]
    public float zigTurnSpeedFactor = 1f;
    [Min(0f)]
    [Tooltip("Additional stationary time in seconds to reorganize workers and ropes.")]
    public float zigRegroupSeconds = 0f;
    [Tooltip("Limit ZigZag throughput during auxiliary lifting.")]
    public bool useZigLiftHeadway = false;
    [Min(0f)]
    [Tooltip("Seconds per block per course, including handling and reset.")]
    public float zigLiftSecondsPerStep = 60f;
    [Min(1)]
    [Tooltip("Independent lifting crews working in consecutive stages.")]
    public int zigLiftCrews = 1;

    /// <summary>
    /// internal ramp with straight ramp maximum height.
    /// </summary>
    public float internalRampStraightRampHigh = 40.0f;
    [Tooltip("Exclude transport statistics for courses served by the lower straight ramp.")]
    public bool excludeLowerInternalTransport = false;
    /// <summary>
    /// Min Height Spiral Ramp 
    /// </summary>
    public float MinHeightSpiralRamp = 0;
    [Tooltip("Maximum elevation of Stephen's secondary spiral ramp.")]
    public float maxHeightFeasibleSpiralRamp = 142f;
    [Tooltip("Width of Stephen's secondary spiral ramp in metres.")]
    [Min(0.1f)]
    public float feasibleSpiralWidth = 5.5f;
    [Tooltip("Secondary spiral ramp gradient in percent.")]
    [Min(0.1f)]
    public float feasibleSpiralGradient = 16f;
    /// <summary>
    /// Transparency for see internal ramp
    /// </summary>
    public float pyramidTransparency = 0.25f;
    /// <summary>
    /// The height the ramp change to holeHeight2,holeWide2 in block units.
    /// </summary>
    public int heightChangeRampConf = 10000;
    /// <summary>
    /// The height of the ramp's passage in block units second part.
    /// </summary>
    public int holeHeight2 = 4;
    /// <summary>
    /// The width of the ramp's passage in block units second part.
    /// </summary>
    public int holeWide2 = 2;
    /// <summary>
    /// The width of the ramp's passage in block units second part in a Straight Ramp
    /// </summary>
    public int holeWideStraightRamp = 3;

    // --- Block and Calculation Data ---
    /// <summary>
    /// The total number of blocks calculated for the pyramid.
    /// </summary>
    public int numberOfBlocks = 0;
    /// <summary>
    /// The number of blocks actually rendered in the scene.
    /// </summary>
    public int numberOfBlocksDrawn = 0;
    /// <summary>
    /// A limit for the maximum number of blocks to draw, for performance reasons.
    /// </summary>
    public int maxBlocks = 100;
    /// <summary>
    /// The calculated total length of the ramp path.
    /// </summary>
    public float path_length = 0;
    /// <summary>
    /// The calculated total height of the pyramid after adjusting for block height.
    /// </summary>
    public float total_height = 0;
    /// <summary>
    /// The average mass of a single block in kilograms.
    /// </summary>
    public float massBlock = 2267.96f;
    /// <summary>
    /// The average hauling mass per trip.
    /// </summary>
    public float haulingMassPerTrip = 2267.96f;
    /// <summary>
    /// The coefficient of friction used in physics calculations.
    /// </summary>
    public float frictionCoef = 0.7f;
    /// <summary>
    /// An option to select different ramp calculation methods.
    /// </summary>
    public int optionRamp = 0;
    /// <summary>
    /// The total calculated force required for construction.
    /// </summary>
    public double totalForce = 0;
    /// <summary>
    /// The portion of the total force expended on the ramp.
    /// </summary>
    public double totalForceRamp = 0;
    /// <summary>
    /// The total distance all blocks are moved.
    /// </summary>
    public double totalLength = 0;
    /// <summary>
    /// The portion of the total distance traveled on the ramp.
    /// </summary>
    public double totalLengthRamp = 0;
    /// <summary>
    /// Pyramid Volume
    /// </summary>
    public float PyramidVolume = 0f;
    /// <summary>
    /// Embankment Volume
    /// </summary>
    public float EmbankmentVolume = 0f;
    public double ArnoldNetStoneVolume = 0.0;    
    /// <summary>
    /// Single ramp IER face start
    /// </summary>
    public RampPositionFace SingleRampFaceStart = RampPositionFace.NorthFace;

    [Tooltip("Enables dynamic mass limits based on Stephen's equations for Spurred/Feasible ramps.")]
    public bool useStephenMassLimits = false;

    [Tooltip("Base coefficient for Stephen's Spurred Spiral Ramp equation (default 108000).")]
    public float stephenCoefficient = 108000f;

    [Tooltip("Exponent for Stephen's equation (default -0.788).")]
    public float stephenExponent = -0.788f;

    [Tooltip("Limit ordinary Spurred loads to the configured hauling mass per trip.")]
    public bool limitSpurredHaulingMass = false;

    [Tooltip("Longitudinal spacing between hauling rows in metres (Stephen, 2020).")]
    [Min(0.01f)]
    public float spurredRowSpacing = 0.65f;

    [Tooltip("Maximum hauling mass per trip for Feasible ramps at the initial straight ramp / limestone maximum (kg).")]
    public float feasibleInitialStraightRampMaxMass = 8000f;

    [Tooltip("Maximum hauling mass per trip for Feasible ramps at the upper platform (kg).")]
    public float feasiblePlatformMaxMass = 2000f;

    [Tooltip("Maximum hauling mass per trip for Feasible ramps at the secondary spiral ramp (kg).")]
    public float feasibleSecondarySpiralMaxMass = 6000f;

    [Tooltip("Use whole standard blocks per trip when the hauling capacity allows it. Otherwise, retain mass-equivalent transport for smaller stones.")]
    public bool useFeasibleWholeBlockTrips = false;

    [Tooltip("Minimum baseline safety buffer when team length is minimal (m).")]
    public float bufferMin = 5.0f;

    [Tooltip("Coupling factor scaling the safety buffer based on the team length (f_team).")]
    public float teamBufferFactor = 0.20f;

    [Tooltip("Transition height up to which 2 working lanes operate (m, default 71m).")]
    public float stephenFeasibleTransitionHeight = 71.0f;

    [Tooltip("Number of working lanes below the transition height.")]
    public int stephenLanesBelowTransition = 2;

    [Tooltip("Number of working lanes above the transition height.")]
    public int stephenLanesAboveTransition = 1;

    [Header("Lehner Ramp Parameters")]
    [Tooltip("Initial quarry approach ramp slope in degrees.")]
    public float lehnerInitialSlope = 6.6f;
   
    [Tooltip("West side road bed slope in degrees.")]
    public float lehnerWestSlope = 7.3f;
    
    [Tooltip("Intermediate turns slope in degrees.")]
    public float lehnerMidSlope = 12.0f;

    [Tooltip("Final upper section slope near the apex in degrees.")]
    public float lehnerFinalSlope = 18.65f;
    
    // --- Materials and GameObjects ---
    /// <summary>
    /// Material for the standard pyramid blocks.
    /// </summary>
    public Material m_Material;
    /// <summary>
    /// Material for the corner blocks.
    /// </summary>
    public Material m_Material_corner;
    /// <summary>
    /// Material for wooden elements like cylinders.
    /// </summary>
    public Material m_Material_wood;
    /// <summary>
    /// A blank or placeholder material.
    /// </summary>
    public Material m_Material_Blank;
    /// <summary>
    /// Material for the ramp floor.
    /// </summary>
    public Material m_Material_floor;
    /// <summary>
    /// Material for the adobe.
    /// </summary>
    public Material m_Material_adobe;
    /// <summary>
    /// Reference to the main camera in the scene.
    /// </summary>
    public Camera cam;
    /// <summary>
    /// Prefab for a palm tree GameObject.
    /// </summary>
    public GameObject Palm;
    /// <summary>
    /// Prefab for a dromedary (camel) GameObject.
    /// </summary>
    public GameObject Dromader;
    /// <summary>
    /// Prefab for the Eiffel Tower, likely for scale comparison.
    /// </summary>
    public GameObject Eiffel;
    /// <summary>
    /// Prefab for a human figure, for scale.
    /// </summary>
    public GameObject Man;
    /// <summary>
    /// Array of prefabs for standard blocks.
    /// </summary>
    public GameObject[] RockPrefab;
    /// <summary>
    /// Prefab for a divisible block.
    /// </summary>
    public GameObject RockDivPrefab;
    /// <summary>
    /// Prefab for corner pieces.
    /// </summary>
    public GameObject CornerPrefab;
    /// <summary>
    /// Parent GameObject to organize the generated blocks.
    /// </summary>
    public GameObject objParent;
    /// <summary>
    /// Prefab for granite block type 1.
    /// </summary>
    public GameObject graniteRockPrefab1;
    /// <summary>
    /// Prefab for granite block type 2.
    /// </summary>
    public GameObject graniteRockPrefab2;
    /// Prefab for granite block type 3. Limestone
    /// </summary>
    public GameObject graniteRockPrefab3;
    /// <summary>
    /// Prefab for the pyramidion (capstone).
    /// </summary>
    public GameObject piramidon;
    /// <summary>
    /// Prefab for terrace ramp
    /// </summary>
    public GameObject courseRampPrefab;
    /// <summary>
    /// Draw half terrace for granite blocks
    /// </summary>
    public bool DrawHalfCourseForGraniteBlocks=false;
    /// <summary>
    /// Draw pullers according to the block size
    /// </summary>
    public DrawGranitePullers DrawGranitePullers = DrawGranitePullers.pullersmean;
    /// <summary>
    /// Draw pullers according to the block size
    /// </summary>
    public int NumberOfRopesGroups = 12;
    /// <summary>
    /// Distance pullers X axis
    /// </summary>
    public float distancePullersX = 0.8f;
    /// <summary>
    /// Distance pullers Z axis
    /// </summary>
    public float distancePullersZ = 1.0f;
    /// <summary>
    /// Prefab for a stone sledge.
    /// </summary>
    public GameObject stone_sled;
    /// <summary>
    /// Prefab for an Egyptian worker figure.
    /// </summary>
    public GameObject Egyptian_body;

    // --- Generation and Display Options ---
    /// <summary>
    /// Toggles the visibility of the Eiffel Tower.
    /// </summary>
    public bool showEiffel = false;
    /// <summary>
    /// Toggles the visibility of the human figure at the base.
    /// </summary>
    public bool showMan = false;
    /// <summary>
    /// Toggles visibility of the human figure at the top of the ramp.
    /// </summary>
    public bool showManFinalRamp = false;
    /// <summary>
    /// Toggles the 2-ramp construction method.
    /// </summary>
    public bool Method2Ramp = false;
    /// <summary>
    /// Toggles the 4-ramp construction method.
    /// </summary>
    public bool Method4Ramp = false;
    /// <summary>
    /// Toggles the inside ramp construction method.
    /// </summary>
    public bool MethodInsideRamp = false;
    /// <summary>
    /// Toggles the 8-ramp construction method.
    /// </summary>
    public bool Method8Ramp = false;
    /// <summary>
    /// Toggles the 16-ramp construction method.
    /// </summary>
    public bool Method16Ramp = false;
    /// <summary>
    /// If true, draws the pyramid only up to a specific row.
    /// </summary>
    public bool DrawUntilRow = false;
    /// <summary>
    /// If true, draws only a specific row.
    /// </summary>
    public bool DrawOnlyRow = false;
    /// <summary>
    /// If true, draws the pyramid only up to a specific iteration (turn).
    /// </summary>
    public bool DrawUntilTurn = false;
    /// <summary>
    /// Toggles drawing the outer casing stones.
    /// </summary>
    public bool DrawCasing = false;
    /// <summary>
    /// The specific row to draw for DrawUntilRow or DrawOnlyRow.
    /// </summary>
    public int DrawRow = 0;
    /// <summary>
    /// The specific iter (turn) to draw for DrawUntilTurn or DrawOnlyTurn.
    /// </summary>
    public int DrawTurn = 0;
    /// <summary>
    /// The number of outer block layers to draw.
    /// </summary>
    public int DrawBlocks = 1;
    /// <summary>
    /// A counter for deleted blocks.
    /// </summary>
    public int DeletedBlocks = 0;
    /// <summary>
    /// Toggles drawing the ramp walls.
    /// </summary>
    public bool DrawWall = true;
    /// <summary>
    /// Toggles drawing the ramp floor.
    /// </summary>
    public bool DrawFloor = true;
    /// <summary>
    /// Toggles drawing wooden cylinders at corners.
    /// </summary>
    public bool DrawWoodenCyl = true;
    /// <summary>
    /// Toggles drawing Egyptian worker figures.
    /// </summary>
    public bool DrawEgyptians = true;
    /// <summary>
    /// Toggles drawing the granite blocks for the King's Chamber.
    /// </summary>
    public bool DrawGranite = true;
    /// <summary>
    /// A master toggle to draw all elements.
    /// </summary>
    public bool DrawAll = false;
    /// <summary>
    /// Toggles the visibility of the ramp structures.
    /// </summary>
    public bool showRamps = true;
    /// <summary>
    /// Direction ramps clockwise
    /// </summary>
    public bool directionRampsClockwise = true;
    /// <summary>
    /// If true, only draws half of the pyramid for inspection.
    /// </summary>
    public bool halfPyramid = false;
    /// <summary>
    /// If true, Draw Pyramid interior
    /// </summary>
    public bool DrawPyramidInterior = false;
    /// <summary>
    /// If true, Draw Pyramid interior transparent
    /// </summary>
    public bool DrawPyramidInteriorTransparent = true;
    /// <summary>
    /// Pyramid interior GameObject
    /// </summary>
    public GameObject PyramidInterior;
    /// <summary>
    /// decomisioning Pyramid 
    /// </summary>
    public bool Decomisioning = false;
    /// <summary>
    /// decomisioning Pyramid timelapse
    /// </summary>
    public bool AnimateDecommissioning = false;
    /// <summary>
    /// decomisioning Pyramid timelapse
    /// </summary>
    public float DecommissioningTimeLapse = 0.1f;
    /// <summary>
    /// % decomisioning Pyramid step
    /// </summary>
    public float DecommissioningStep = 0.05f; 
    /// <summary>
    /// Ommited Pyramid blocks 
    /// </summary>
    public List<GameObject> DetectedDeletedBlocks;
    /// <summary>
    /// Straight Ramp Face starting position
    /// </summary>
    public RampPositionFace StraightRampFace = RampPositionFace.NorthFace;
    /// <summary>
    /// Height corners initial ramp 
    /// </summary>
    public float HeightCornerInitialRamp = 0.0f;
    public float HeightCornerInitialRamp2 = 0.0f;
    public float HeightCornerInitialRamp3 = 0.0f;
    public float HeightCornerInitialRamp4 = 0.0f;
    
    public PyramidInstanceManager blockManager; 
    public bool useGPUInstancing = true;
    public FastConstructionEffect constructionEffect;
    public PyramidLogisticsAnimator PyramidLogisticsAnimator;

    // --- Logging and Export Options ---
    /// <summary>
    /// The filename for the CSV iteration output log.
    /// </summary>
    public string csvitername = "pyramid_iter.csv";
    /// <summary>
    /// The filename for the CSV row output log.
    /// </summary>
    public string csvrowname = "pyramid_row.csv";
    /// <summary>
    /// The filename for the CSV headway output log.
    /// </summary>
    public string csvheadway = "pyramid_headway.csv";
    /// <summary>
    /// The filename for the text output log.
    /// </summary>
    public string txtname = "pyramid.txt";
    /// <summary>
    /// Toggles logging info for each level.
    /// </summary>
    public bool showInfoLevel = true;
    /// <summary>
    /// Toggles logging total info for each level.
    /// </summary>
    public bool showInfoLevelTotal = true;
    /// <summary>
    /// Toggles logging decrement info between levels.
    /// </summary>
    public bool showInfoLevelDec = true;
    /// <summary>
    /// Toggles logging info for each row.
    /// </summary>
    public bool showInfoRow = true;
    /// <summary>
    /// If true, exports the generated pyramid as an OBJ file on start.
    /// </summary>
    public bool exportPyramidObj = false;
    /// <summary>
    /// If true, combines meshes during OBJ export for better performance.
    /// </summary>
    public bool exportCombineMeshes = false;
    /// <summary>
    /// The name of the subfolder for OBJ exports.
    /// </summary>
    public string exportSubFolder = "PyramidModels"; // The name of the subfolder for exporting
    /// <summary>
    /// The name of the output OBJ file (without extension).
    /// </summary>
    public string outputFileName = "MyExportedPyramid"; // Name of the output OBJ file (without the extension)


    // --- Physics and Performance Options ---
    /// <summary>
    /// Sets the generated GameObjects as static for performance optimization.
    /// </summary>
    public bool isStatic = true;
    /// <summary>
    /// Adds a Rigidbody component to blocks for physics simulation.
    /// </summary>
    public bool isRigidBody = false;
    /// <summary>
    /// Adds FixedJoint components between blocks if they have Rigidbodies.
    /// </summary>
    public bool useFixedJoints = false;
    /// <summary>
    /// The physics layer for the blocks.
    /// </summary>
    public LayerMask blockLayer;

    // --- Advanced Method Parameters ---
    /// <summary>
    /// Number of granite blocks of type 1 < 50 tons.
    /// </summary>
    public int numOfGraniteRock1 = 6;
    /// <summary>
    /// Number of granite blocks of type 2 > 50 tons.
    /// </summary>
    public int numOfGraniteRock2 = 45;
    /// <summary>
    /// Number of granite blocks of type 2 > 50 tons. Limestone
    /// </summary>
    public int numOfGraniteRock3 = 24;
    /// <summary>
    /// Minimum height (in meters) to start placing granite blocks.
    /// </summary>
    public int minHeightGraniteRock = 43;
    /// <summary>
    /// Maximum height to place granite blocks.
    /// </summary>
    public int maxHeightGraniteRock = 60;
    /// <summary>
    /// Maximum height to place limetone blocks.
    /// </summary>
    public int maxHeightGraniteRock2 = 68;
    /// <summary>
    /// Minimum base size to use a 2-ramp system.
    /// </summary>
    public int minBaseSize2Ramps = 20;
    /// <summary>
    /// Minimum base size to use a 4-ramp system.
    /// </summary>
    public int minBaseSize4Ramps = 40;
    /// <summary>
    /// Minimum base size to use an 8-ramp system.
    /// </summary>
    public int minBaseSize8Ramps = 80;
    /// <summary>
    /// Minimum base size to use a 16-ramp system.
    /// </summary>
    public int minBaseSize16Ramps = 160;
    /// <summary>
    /// average headway
    /// </summary>
    public float AverageHeadway = 4.0f;
    /// <summary>
    /// min headway
    /// </summary>
    public float MinHeadway = 2.0f;
    /// <summary>
    /// max headway
    /// </summary>
    public float MaxHeadway = 13.0f;
    /// <summary>
    /// Working Year Minutes
    /// </summary>
    public float WorkingYearMinutes = 187200f;
    /// <summary>
    /// Headway Type 
    /// </summary>
    public PyramidHeadwayType PyramidHeadwayType = PyramidHeadwayType.Single_Ramp;

    public bool useUpperRampTeamAdjustment = false;
    /// <summary>
    /// Sledge size in meters, used for calculating the number of pullers and their spacing.
    /// </summary>
    public float sledgeLength = 3.0f;
    /// <summary>
    /// Safety distance size in meters to avoid collisions between blocks and pullers
    /// </summary>
    public float dynamicBuffer = 15.0f;
    /// <summary>
    /// Sequenced 
    /// </summary>
    public Boolean Sequenced = false;
    /// <summary>
    /// Show GUI 
    /// </summary>
    public Boolean ShowGUI = true;
    /// <summary>
    /// Notch N1
    /// </summary>
    public GameObject notchN1;
    /// <summary>
    /// Notch N2
    /// </summary>
    public GameObject notchN2;
    /// <summary>
    /// Notch N3
    /// </summary>
    public GameObject notchN3;
    /// <summary>
    /// Cavity N1
    /// </summary>
    public GameObject CavityC1;
    /// <summary>
    /// Cavity N2
    /// </summary>
    public GameObject CavityC2;
    /// <summary>
    /// Show Notches and Cavities 
    /// </summary>
    public Boolean ShowKhufuNotchs = false;
    /// <summary>
    /// display game object on finish
    /// </summary>
    public GameObject DisplayGameObjectOnFinish;
    /// <summary>
    /// final camera rotation angle Y on finish
    /// </summary>
    public float finalRotationAngleY = 0f;
    /// <summary>
    /// Camera position face
    /// </summary>
    public CameraPositionFace cameraPositionFace = CameraPositionFace.NorthFace;
    /// <summary>
    /// Orbit camera on finish 
    /// </summary>
    public bool OrbitCameraOnFinish = false;
    /// <summary>
    /// Speed of orbit camera on finish
    /// </summary>
    public float OrbitSpeed = 10.0f;
    /// <summary>
    /// Camera orbit distance factor
    /// </summary>
    public float camOrbitDistanceFactor = 1.5f;
    /// <summary>
    /// Camera orbit heigh offset factor
    /// </summary>
    public float camOrbitHeightOffsetFactor = 0.6f;
    /// <summary>
    /// Progress bar UI
    /// </summary>
    public ProgressBarUI progressBar;
    /// <summary>
    /// Point in the middle of the ramp in the lastest iteration
    /// </summary>
    public Vector3 lastRampMidPoint = Vector3.zero;
    /// <summary>
    /// use blocks course thickness
    /// </summary>
    public bool useKhufuCourseHeights = false;
    public bool useKhafreCourseHeights = false;
    /// <summary>
    /// Granite Megaliths project
    /// </summary>
    [Header("Granite Megalith Project")]
    [Tooltip("Toggle to enable logging for the megalith calculations.")]
    public bool showInfoGranite = false;
    [Tooltip("Number of 10-ton granite megalith blocks.")]
    public int numberOfGranite10tons = 6;
    [Tooltip("Number of 40-ton limestone megalith blocks.")]
    public int numberOfLimestone40tons = 24;
    [Tooltip("Number of 50-ton granite megalith blocks.")]
    public int numberOfGranite50tons = 0;
    [Tooltip("Number of 60-ton granite megalith blocks.")]
    public int numberOfGranite60tons = 0;
    [Tooltip("Number of 70-ton granite megalith blocks.")]
    public int numberOfGranite70tons = 45;
    [Tooltip("Number of 80-ton granite megalith blocks.")]
    public int numberOfGranite80tons = 0;
    [Tooltip("The course (row) number where the King's Chamber blocks start.")]
    public int startCourseKingsChamber = 60;
    [Tooltip("The course (row) number where the King's Chamber blocks end.")]
    public int endCourseKingsChamber = 85;
    [Tooltip("The course (row) number where the King's Chamber Gablete blocks end.")]
    public int endCourseGableteKingsChamber = 96;
    [Tooltip("Average force per puller in Newtons.")]
    public float forcePerPullerNewtons = 250.0f;
    [Tooltip("Angle of the mezzanine ramps in degrees.")]
    public float mezzanineRampAngleDegrees = 3.0f;
    [Tooltip("Friction coeficient of the mezzanine ramps and ground.")]
    public float mezzanineFrictionCoef = 0.2f;
    [Tooltip("Horizontal transfer distance on the terrace in meters.")]
    public float horizontalTransferDistanceMeters = 10.0f;
    [Tooltip("Setup time per course in hours.")]
    public float setupTimePerCourseHours = 2.0f;
    [Tooltip("Number of setup groups working in parallel.")]
    public int setupTimePerCourseGroups = 6;
    [Tooltip("The average speed of the pullers ramp in m/s.")]
    public float pullingSpeedRampMetersPerSecond = 0.15f;
    [Tooltip("The average speed of the pullers terrace in m/s.")]
    public float pullingSpeedTerraceMetersPerSecond = 0.20f;
    [Tooltip("Use a capstan for force multiplication.")]
    public bool useCapstan = true;
    [Tooltip("Friction coefficient for capstan calculations (μ).")]
    public float frictionCoefCapstan = 0.3f;
    [Tooltip("Wrap angle of the rope on the capstan in radians (e.g., PI for 180 degrees).")]
    public float capstanWrapAngleRadians = Mathf.PI;
    [Tooltip("Filename for the granite calculation CSV log.")]
    public string csvGraniteName = "pyramid_granite.csv";
    public float totalGraniteMoveTimeWorkingYears = 0f;
    [Header("Embankment Analysis")]
    [Tooltip("Export the mathematical exterior volume distribution by course.")]
    public bool exportStraightEmbankment = false;
    [Tooltip("Export the Feasible embankment distribution by course.")]
    public bool exportFeasibleEmbankment = false;
    [Tooltip("Export the independent Spurred embankments by segment.")]
    public bool exportSpurredEmbankment = false;
    [Tooltip("Export the physical and incremental Lehner embankment volumes.")]
    public bool exportLehnerEmbankment = false;
    // EMB6A: Exterior volume distribution by physical course.
    public bool exportSpiralEmbankment = false;
    [Tooltip("Export gross stone volume and incremental ramp leveling fill by course.")]
    public bool exportIEREmbankment = false;
    [Tooltip("Export the physical ZigZag embankment by course.")]
    public bool exportZigZagEmbankment = false;
    [Tooltip("Bulk density of placed embankment material in kg/m3.")]
    [Min(1f)]
    public float embankmentDensity = 2000f;
    [Tooltip("Spreading and grading time in minutes per placed cubic metre.")]
    [Min(0f)]
    public float embPrepMinPerM3 = 0f;
    [Tooltip("Compaction time in minutes per placed cubic metre.")]
    [Min(0f)]
    public float embCompMinPerM3 = 0f;
    [Tooltip("Fraction of combined site work that can overlap fill transport.")]
    [Range(0f, 1f)]
    public float embOverlap = 0f;
    [Tooltip("Dismantling time as a percentage of uphill fill transport time.")]
    [Range(0f, 100f)]
    public float embDismantlingPercent = 0f;
    [Tooltip("Available fill crews. Each crew works on one Spiral front at a time.")]
    [Range(1, 4)]
    public int spiralFillCrews = 1;
    [Tooltip("Percentage of Arnold leveling fill retained after channel closure.")]
    [Range(0f, 100f)]
    public float arnoldRetainedFillPercent = 100f;
    [Tooltip("Build lower landing supports at their physical courses with an independent crew.")]
    public bool zigAdvanceSupports = false;

    // Treat elevations within 0.1 mm of the upper limit as the same level.
    private bool BelowFeasibleSpiralTop(float y)
    {
        return y < maxHeightFeasibleSpiralRamp - 0.0001f;
    }

    // Static, read-only list of the heights of the Khufu courses.
    private static readonly List<float> khufuCourseHeights = new List<float>
    {
        1.5f, 1.24f, 1.2f, 1.02f, 0.99f, 0.9f, 1.0f, 0.97f, 0.93f, 0.915f, 0.865f, 0.76f, 0.76f, 0.75f, 0.75f, 0.735f, 0.75f, 0.83f, 0.95f, 0.62f, 0.58f, 0.87f, 0.89f, 0.83f, 0.8f, 0.74f, 0.78f, 0.69f, 0.65f, 0.64f, 0.73f, 0.72f, 0.54f, 0.66f, 1.27f, 1.0f, 0.97f, 0.95f, 0.84f, 0.84f, 0.83f, 0.72f, 0.83f, 1.06f, 0.97f, 0.73f, 0.9f, 0.905f, 0.86f, 0.7f, 0.725f, 0.61f, 0.68f, 0.63f, 0.69f, 0.55f, 0.62f, 0.685f, 0.75f, 0.7f, 0.675f, 0.635f, 0.655f, 0.675f, 0.66f, 0.605f, 0.86f, 0.835f, 0.78f, 0.64f, 0.71f, 0.675f, 0.66f, 0.8f, 0.76f, 0.62f, 0.64f, 0.6f, 0.595f, 0.625f, 0.6f, 0.6f, 0.6f, 0.67f, 0.575f, 0.67f, 0.66f, 0.58f, 0.61f, 0.97f, 0.905f, 0.835f, 0.775f, 0.68f, 0.63f, 0.605f, 0.61f, 1.0f, 0.995f, 0.905f, 0.85f, 0.74f, 0.76f, 0.68f, 0.675f, 0.64f, 0.635f, 0.755f, 0.68f, 0.59f, 0.605f, 0.595f, 0.6f, 0.58f, 0.575f, 0.675f, 0.58f, 0.905f, 0.83f, 0.75f, 0.745f, 0.67f, 0.66f, 0.63f, 0.58f, 0.605f, 0.595f, 0.59f, 0.7f, 0.65f, 0.605f, 0.565f, 0.555f, 0.545f, 0.61f, 0.58f, 0.68f, 0.65f, 0.57f, 0.56f, 0.56f, 0.565f, 0.74f, 0.685f, 0.6f, 0.59f, 0.56f, 0.56f, 0.7f, 0.635f, 0.595f, 0.59f, 0.55f, 0.55f, 0.54f, 0.545f, 0.545f, 0.545f, 0.545f, 0.545f, 0.6f, 0.59f, 0.645f, 0.56f, 0.54f, 0.54f, 0.545f, 0.525f, 0.535f, 0.54f, 0.53f, 0.52f, 0.495f, 0.53f, 0.53f, 0.525f, 0.53f, 0.53f, 0.675f, 0.635f, 0.6f, 0.58f, 0.56f, 0.545f, 0.53f, 0.52f, 0.525f, 0.52f, 0.525f, 0.54f, 0.515f, 0.52f, 0.52f, 0.52f, 0.585f, 0.605f, 0.565f, 0.55f, 0.575f, 0.565f, 0.572f, 0.544f, 0.565f,0.565f
    };

    // Static, read-only list of the heights of the Khafre courses.
    /*private static readonly List<float> khafreCourseHeights = new List<float>
    {
        1.80f, 1.45f, 1.40f, 1.25f, 1.10f, 1.20f, 1.20f, 1.20f, 1.20f, 1.15f, 
        1.15f, 1.10f, 1.10f, 1.05f, 1.05f, 1.05f, 1.00f, 1.00f, 1.00f, 0.95f,
        0.95f, 0.95f, 0.95f, 0.90f, 0.90f, 0.90f, 0.90f, 0.90f, 0.85f, 0.85f, 
        0.85f, 0.85f, 0.85f, 0.85f, 0.80f, 0.80f, 0.80f, 0.80f, 0.80f, 0.80f,
        0.80f, 0.78f, 0.78f, 0.78f, 0.78f, 0.78f, 0.78f, 0.76f, 0.76f, 0.76f,
        0.76f, 0.76f, 0.76f, 0.75f, 0.75f, 0.75f, 0.75f, 0.75f, 0.75f, 0.75f,
        0.74f, 0.74f, 0.74f, 0.74f, 0.74f, 0.74f, 0.73f, 0.73f, 0.73f, 0.73f,
        0.73f, 0.72f, 0.72f, 0.72f, 0.72f, 0.72f, 0.72f, 0.71f, 0.71f, 0.71f,
        0.71f, 0.71f, 0.70f, 0.70f, 0.70f, 0.70f, 0.70f, 0.70f, 0.69f, 0.69f,
        0.69f, 0.69f, 0.69f, 0.69f, 0.68f, 0.68f, 0.68f, 0.68f, 0.68f, 0.68f, 
        0.68f, 0.67f, 0.67f, 0.67f, 0.67f, 0.67f, 0.67f, 0.66f, 0.66f, 0.66f,
        0.66f, 0.66f, 0.66f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f,
        0.64f, 0.64f, 0.64f, 0.64f, 0.64f, 0.64f, 0.64f, 0.63f, 0.63f, 0.63f,
        0.63f, 0.63f, 0.63f, 0.63f, 0.62f, 0.62f, 0.62f, 0.62f, 0.62f, 0.62f,
        0.62f, 0.61f, 0.61f, 0.61f, 0.61f, 0.61f, 0.61f, 0.61f, 0.60f, 0.60f,
        0.60f, 0.60f, 0.60f, 0.60f, 0.60f, 0.60f, 0.59f, 0.59f, 0.59f, 0.59f,
        0.59f, 0.59f, 0.59f, 0.59f, 0.58f, 0.58f, 0.58f, 0.58f, 0.58f, 0.58f,
        0.58f, 0.58f, 0.57f, 0.57f, 0.57f, 0.57f, 0.57f, 0.57f, 0.57f, 0.57f,
        0.56f, 0.56f, 0.56f, 0.56f, 0.56f, 0.56f, 0.56f, 0.56f, 0.55f, 0.55f,
        0.55f, 0.55f, 0.55f, 0.55f, 0.55f, 0.55f, 0.54f, 0.54f, 0.54f, 0.54f,
        0.54f, 0.54f, 0.54f, 0.54f, 0.53f, 0.53f, 0.53f, 0.53f, 0.53f, 0.53f,
        0.53f, 0.53f, 0.52f, 0.52f, 0.52f, 0.52f, 0.52f, 0.52f, 0.52f, 0.52f
    };*/
    private static readonly List<float> khafreCourseHeights = new List<float>
    {
        1.80f, 1.2175f,1.1406f,0.5511f,0.5767f,0.8651f,1.4033f,1.3457f,1.1919f,0.9356f,
        0.8202f,0.8330f,0.9740f,0.7177f,0.9740f,0.6792f,0.6579f,0.8416f,1.1534f,0.6280f,
        0.6664f,0.7305f,0.6921f,0.8202f,0.6792f,0.6921f,0.7305f,0.6280f,0.5895f,0.7305f,
        0.9868f,0.8715f,0.6985f,0.8138f,0.6472f,0.8651f,0.7690f,1.2560f,0.9996f,1.3841f,
        1.0765f,0.5639f,0.8715f,1.1278f,0.9740f,0.9227f,0.8202f,0.5639f,0.6664f,0.8202f,
        0.6152f,1.0253f,0.8715f,0.7177f,0.5639f,0.6664f,0.6664f,0.5126f,0.5639f,0.6152f,
        0.5126f,0.5639f,0.5639f,0.5126f,0.5126f,0.6664f,0.5639f,0.4614f,0.5126f,0.3588f,
        0.4614f,0.6664f,0.4614f,0.5639f,0.6152f,0.5126f,0.6664f,0.7177f,0.8715f,0.6664f,
        0.7690f,0.5126f,0.6152f,0.5126f,0.4614f,0.5639f,0.4614f,0.5126f,0.9227f,0.7177f,
        0.6664f,0.5639f,0.3588f,0.4614f,0.8715f,0.4614f,1.0765f,0.7690f,0.5126f,0.5126f,
        0.5126f,0.5126f,0.6152f,0.3973f,0.3204f,0.6152f,0.5639f,0.5126f,0.6152f,0.6664f,
        1.0765f,1.0253f,1.1278f,0.8715f,1.2816f,1.0765f,1.0253f,0.9227f,1.0253f,0.8715f,
        1.0253f,1.0253f,0.8715f,0.9740f,0.9227f,1.0253f,0.9227f,1.0125f,0.7818f,0.8715f,
        1.0253f,0.8587f,1.0381f,0.9740f,0.8715f,0.6152f,0.8202f,0.8202f,0.5639f,0.8715f,
        0.8587f,0.8971f,0.6300f,0.6300f,0.6200f,0.6200f,0.6200f,0.6200f,0.6200f,0.5700f,
        0.5700f,0.5700f,0.5700f,0.5700f,0.5700f,0.5700f,0.5700f,0.5700f,0.5500f,0.5500f,
        0.5500f,0.5500f,0.5500f,0.5500f,0.5500f,0.5500f,0.5300f,0.5300f,0.5300f,0.5300f,
        0.5300f,0.5300f,0.5300f,0.5300f,0.5200f,0.5200f,0.5200f,0.5200f,0.5200f,0.5200f,
        0.5200f,0.5200f,0.5100f,0.5100f,0.5100f,0.5100f,0.5100f,0.5100f,0.5100f,0.5100f,
        0.5000f,0.5000f,0.5000f,0.5000f,0.5000f,0.5000f,0.5000f,0.5000f,0.4900f,0.4900f,
        0.4900f,0.4900f,0.4900f,0.4900f,0.4900f
    };   

    private float pyramid_inclination_tg = 0;
    private float ramp_inclination_tg;   
    private float ramp_inclination_atg;
    private float ramp_total_length=0;
    private float g = 9.80665f;
    private string dir;   
    private string textPath;
    private float setbackWide = 0.0f;

    private float x;
    private float z;

    private StreamWriter writer;
    private StreamWriter csviterwriter;
    private StreamWriter csvrowwriter;
    private StreamWriter csvheadwaywriter;
    private StreamWriter csvgranitewriter;

    private int indexblock = 0;
    private int lastLevel = 0;
    private int lastLevelBlocks = 0;
    private int numberOfBlocksFinish = 0;

    private List<GameObject> blocksMidle;
    private List<GameObject> blocksMidle2;   
    
    private GameObject cube1,cube2,cube3,cube4;
    private GameObject cubefloor1, cubefloor2, cubefloor3, cubefloor4;
    private GameObject cubewall1, cubewall2, cubewall3, cubewall4;

    // Current spiral segment geometry for floor rendering.
    private float spiralDrawLength;
    private float spiralDrawHeight;
    private float spiralDrawSetback;
    private float spiralDrawFraction;
    // LH5: Store the first wrapping corner and horizontal transfer.
    private Vector3 lehnerCorner;
    private float lehnerTransfer;
    // LH5D: Store the approach endpoint and wrapping direction.
    private Vector3 lehnerApproach, lehnerExit;

    // Accumulate spiral embankment volumes across all ramp segments.
    private double spiralGrossVolume = 0.0;
    private double spiralNetVolume = 0.0;
    private int spiralEmbankmentCount = 0;
    private double[] spiralTop, spiralVolume, spiralMoment;
    private double spiralOutside;
    // EMB6C: Horizontal travel per metre of vertical rise.
    private double[] spiralRunPerRise;
    // EMB6D.1: Incremental fill volume by construction stage.
    private double[] spiralBuild;
    private int buildFirst, buildLast;
    // EMB11B.3: Volume-weighted rise above the transfer level.
    private double[] feasibleRiseMoment;

    // Secondary spiral corner support measurements.
    private double feasibleCornerVolume = 0.0;
    private int feasibleCornerCount = 0;

    public bool isGenerating = false;

    // Static instance of the comparer to avoid creating a new one for each insertion.
    private static readonly GameObjectYComparer yComparer = new GameObjectYComparer();

    /// <summary>
    /// List of the turning points (iterations) of the IER ramp.
    /// </summary>
    private List<TurningPoint> _ierTurningNodes;
    /// <summary>
    /// Safety limit to prevent infinite loops if the slope is 0 or at the apex
    /// </summary>
    private const int MAX_TURNING_ITERATIONS = 500;

    // TotalPullers is the team size needed *without* a capstan
    private int totalPullers10t;
    private int totalPullers40t;
    private int totalPullers50t;
    private int totalPullers60t;
    private int totalPullers70t;
    private int totalPullers80t;

    // CapstanOperators is the smaller team applying the *reduced* force
    private int capstanOperators10t;
    private int capstanOperators40t;
    private int capstanOperators50t;
    private int capstanOperators60t;
    private int capstanOperators70t;
    private int capstanOperators80t;
    
    // GPU optimization variables
    [HideInInspector]
    public Dictionary<Material, List<Matrix4x4[]>> gpuBatches = new Dictionary<Material, List<Matrix4x4[]>>();
    [HideInInspector]
    public Dictionary<Material, Mesh> materialToMesh = new Dictionary<Material, Mesh>();
    [HideInInspector]
    public bool canDrawGPU = false;

    // Enable deferred GPU instancing for regular pyramid blocks.
    public bool useDirectGPUInstancing = false;

    // Store regular blocks until all ramp cutting volumes are available.
    private readonly List<(GameObject prefab, Vector3 position,
        Vector3 scale, Transform parent)> pendingGPUBlocks = new();

    // List to store edge metrics per iteration
    private List<IterationEdgeMetrics> iterationEdgeMetricsList = new List<IterationEdgeMetrics>();

    // Full pyramid edge calculation from base to apex
    private float halfBase;
    private float pyramidAngleRad;
    // Full edge length from corner (bs2, 0, bs2) to apex (0, Height, 0)
    private float fullPyramidEdgeLength;

    // Track each deleted block only once across all ramp triggers.
    private readonly HashSet<int> deletedBlockIds = new HashSet<int>();
    public bool TryRegisterDeletedBlock(GameObject block)
    {
        return deletedBlockIds.Add(block.GetInstanceID());
    }

    // Store original course mass and HEADWAY times for EMB3.
    private readonly Dictionary<int,
       (double stoneT, double fixedMin, double adaptiveMin, int fronts)>
        emb3Rows = new Dictionary<int, (double, double, double, int)>();

    // EMB14D: Store actual ZigZag hauling parameters and stone times.
    private readonly Dictionary<int, (
        double payload,
        double fixedH,
        double adaptiveH,
        double stoneF,
        double stoneA)> zigRates = new();

    // EMB12G: Store the actual Spurred hauling parameters by course.
    private readonly Dictionary<int,
        (double kg, int lanes, double fixedGap, double adaptiveGap)>
        spurredRates =
        new Dictionary<int, (double, int, double, double)>();

    // EMB12H: Spiral fill within the shared construction interval.
    private double[] spurredShared;

    // Available straight ramp stoppages by course.
    private readonly Dictionary<int, (double f, double a)>
        spurredStops = new Dictionary<int, (double, double)>();

    private readonly List<(
            int row, double lower, double thickness,
            double stone, int ramps, double width, double run
        )> ierEmbankmentRows =
            new List<(int, double, double, double, int, double, double)>();

    // EMB11B.2: Store the geometry and exterior volume of each support.
    private readonly List<(int index, double bottom, double top, double volume)>
        feasibleSupports = new List<(int, double, double, double)>();

    // EMB12A: Store individual straight and spiral volumes.
    private readonly List<(
        string name,
        double gross,
        double outside,
        double drawn)>
        spurredVolumes =
            new List<(string, double, double, double)>();

    // Store original layer geometry before visual clipping.
    private readonly List<(int part, Bounds box, Matrix4x4 inv)>
        spurredLayers = new List<(int, Bounds, Matrix4x4)>();

    // EMB16C: Accumulate overlapping exterior fill only.
    private double lehnerOverlap;

    // EMB16E: Straight, four wraps and transfer support.
    private double[,] lhPhys, lhBuild;

    // EMB16F: Physical volume moments and effective ramp geometry.
    private double[] lhMoment, lhTop, lhCot;

    // Distribute a volume proportionally across course boundaries.
    private void LhRange(double[,] dst, int part,
        double a, double b, double v)
    {
        if (dst == null || b <= a || v <= 0) return;

        double dz = blockheight;

        for (int k = Math.Max(0, (int)Math.Floor(a / dz));
             k < dst.GetLength(1) && k * dz < b; k++)
        {
            double dy = Math.Min(b, (k + 1) * dz)
                      - Math.Max(a, k * dz);

            double share = v * dy / (b - a);

            dst[part, k] += share;

            // Accumulate the first vertical moment of physical fill only.
            if (dst == lhPhys)
                lhMoment[k] += share * (Math.Max(a, k * dz) + dy / 2);
        }
    }

    // EMB12E: Physical and incremental volumes by segment and course.
    private double[,] spurredPhysical, spurredAdded;

    // Keep the last ZigZag segment and landing geometry consistent.
    private const int ZigLastLevel = 10;

    // Provide clearance between incoming and outgoing ramp lanes.
    private float ZigLaneSpacing =>
        Mathf.Max(holeWide, holeWide2) * blockwide + 0.19f;

    // This runs in the editor whenever a value is changed in the Inspector.
    private void OnValidate()
    {
        // If the selected option is not 'Default', update the dimensions.
        if (selectedPyramid != PyramidType.Default)
        {
            switch (selectedPyramid)
            {
                case PyramidType.Khufu:
                    BaseSize = 230.36f;
                    Height = 146.50f;
                    PyramidInclination = 51.84f;
                    blockheight = 0.71f;
                    break;

                case PyramidType.Khafre:
                    BaseSize = 215.25f;
                    Height = 143.50f;
                    PyramidInclination = 53.13f;
                    blockheight = 0.70f;
                    break;

                case PyramidType.Menkaure:
                    BaseSize = 108.5f;
                    Height = 65.5f;
                    PyramidInclination = 51.34f;
                    blockheight = 0.65f;
                    break;

                case PyramidType.Bent_bottom:
                    BaseSize = 188.0f;
                    Height = 47f; // Total height of the pyramid.
                    PyramidInclination = 54.5f;
                    blockheight = 0.66f; // An average value.
                    break;

                case PyramidType.Bent_top:
                    BaseSize = 124.5f;
                    Height = 58f; // Total height of the pyramid.
                    PyramidInclination = 43.3f;
                    blockheight = 0.66f; // An average value.
                    break;

                case PyramidType.Red:
                    BaseSize = 220.0f;
                    Height = 104.4f;
                    PyramidInclination = 43.3f;
                    blockheight = 0.6f;
                    break;
            }
        }
    }

    void Awake()
    {
        // Initialize the list to prevent errors
        DetectedDeletedBlocks = new List<GameObject>();
    }

    /// <summary>
    /// Public method to safely start the pyramid generation process.
    /// </summary>
    public void StartGeneration()
    {
        if (!isGenerating)
        {
            StartCoroutine(CreatePyramidCoroutine());
        }
        else
        {
            Debug.LogWarning("Generation is already in progress.");
        }
    }

    private void OpenLogFiles()
    {
        try
        {
            // Clear previous pyramid if any
            dir = Application.dataPath + "/../";
            textPath = Path.Combine(dir, txtname);
            Debug.Log("File : " + textPath);
            writer = new StreamWriter(textPath, false);
            if (showInfoLevel || showInfoLevelTotal || showInfoLevelDec)
            {
                textPath = Path.Combine(dir, csvitername);
                Debug.Log("File : " + textPath);
                csviterwriter = new StreamWriter(textPath, false);
                csviterwriter.WriteLine("Course;Height;blocks;Separation;New base size;Length;Ramp inclination;Start height;% total height;Ramp length (m)");
            }
            else
                csviterwriter = null;
            if (showInfoRow)
            {
                textPath = Path.Combine(dir, csvrowname);
                Debug.Log("File : " + textPath);
                csvrowwriter = new StreamWriter(textPath, false);
                csvrowwriter.WriteLine("Row;blocks;ramp inclination;Ramp length (m);Ramp length total (m);ramp internal inclination iter;ramp height inclination iter;Ramp length (m) iter;distance blocks (Km);distance blocks Ramp (Km);distance blocks Horiz (Km);Sum force blocks (MJ);Sum Vert. force blocks (MJ);Sum Horiz. force blocks (MJ);Vert. force blocks row (MJ);Horiz. force blocks row (MJ);Total force blocks row (MJ);% Decrement blocks;% increase Distance;% increase Force");

                textPath = Path.Combine(dir, csvheadway);
                Debug.Log("File : " + textPath);
                csvheadwaywriter = new StreamWriter(textPath, false);
                csvheadwaywriter.WriteLine("Row;blocks;up ramps;blocks per ramp;stone-hauling team;fixed headway(min);adaptative headway(min);total time(min);adaptative total time(min);total time(working years);adaptativive total time(working years)");
            }
            else
            {
                csvrowwriter = null;
                csvheadwaywriter = null;
            }
            if (showInfoGranite)
            {
                textPath = Path.Combine(dir, csvGraniteName);
                Debug.Log("File : " + textPath);
                csvgranitewriter = new StreamWriter(textPath, false);
                csvgranitewriter.WriteLine("row;Percentage;Curse heigh(m);ramp slope(degrees);ramp distance(m);horiz distance(m);total blocks;total displacement time (h);setup time (h);total time (h);total (working years);pullers x blocks;total Work (MJ)");
            }
            else
            {
                csvgranitewriter = null;
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to open log files: {e.Message}");
        }
    }

    private void CloseLogFiles()
    {
        // This method is now safer. It checks if a writer is null before trying to close it.
        try
        {
            writer.Flush();
            writer.Close();
            if (showInfoLevel)
            {
                csviterwriter.Flush();
                csviterwriter.Close();
            }
            if (showInfoRow)
            {
                csvrowwriter.Flush();
                csvrowwriter.Close();
                csvheadwaywriter.Flush();
                csvheadwaywriter.Close();
            }
            if (showInfoGranite)
            {
                csvgranitewriter.Flush();
                csvgranitewriter.Close();
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to close log files: {e.Message}");
        }
    }

    /// <summary>
    /// The main coroutine that handles the entire generation process without freezing the application.
    /// </summary>
    private IEnumerator CreatePyramidCoroutine()
    {
        isGenerating = true;
        canDrawGPU = false;
        gpuBatches.Clear();
        materialToMesh.Clear();
        // Clear deferred blocks before each generation.
        pendingGPUBlocks.Clear();
        if (progressBar) progressBar.Show("Initializing...");
        yield return null; // Wait a frame for UI to update
        pyramid_inclination_tg = getTanFromDegrees(PyramidInclination);
        ramp_inclination_tg = getTanFromDegrees(RampInclination);        

        ramp_inclination_atg = Mathf.Atan(ramp_inclination_tg);

        // Reset counters and accumulated results before each generation.
        numberOfBlocks = 0;
        numberOfBlocksDrawn = 0;
        DeletedBlocks = 0;
        deletedBlockIds.Clear();

        // Reset spiral embankment measurements before generation.
        spiralGrossVolume = 0.0;
        spiralNetVolume = 0.0;
        spiralEmbankmentCount = 0;

        // Reset spiral course measurements.
        spiralTop = spiralVolume = spiralMoment = null;
        spiralOutside = 0.0;
        feasibleRiseMoment = null;
        spiralRunPerRise = null;
        spiralBuild = null;

        // Reset secondary spiral corner measurements.
        feasibleCornerVolume = 0.0;
        feasibleCornerCount = 0;
        feasibleSupports.Clear();

        // Clear previous course data before each generation.
        emb3Rows.Clear();

        // Reset ZigZag hauling data before regeneration.
        zigRates.Clear();

        // Reset Spurred hauling parameters.
        spurredRates.Clear();
        // Reset shared construction stoppages.
        spurredStops.Clear();

        // EMB10A: Reset IER course data before each generation.
        ierEmbankmentRows.Clear();

        // EMB16A: Reset the Lehner embankment measurements.
        if (rampMethod == RampMethodType.Lehner)
        {
            spurredLayers.Clear();
            lehnerOverlap = 0.0;
        }

        if (rampMethod == RampMethodType.Spiral ||
            rampMethod == RampMethodType.Lehner)

        totalForce = 0f;
        totalForceRamp = 0f;
        totalLength = 0f;
        totalLengthRamp = 0f;
        ArnoldNetStoneVolume = 0.0;

        totalGraniteMoveTimeWorkingYears = 0f;
        lastRampMidPoint = Vector3.zero;

        total_height = 0;
        // Avoid adding an extra course due to floating-point rounding.
        int rh = Mathf.CeilToInt(Height / blockheight - 0.0001f);
        Height = rh * blockheight;

        // EMB16E: Reset independent course distributions.
        lhPhys = lhBuild = null;

        if (rampMethod == RampMethodType.Lehner &&
            exportLehnerEmbankment &&
            optionRamp == 1 &&
            !DrawUntilRow && !DrawOnlyRow && !DrawUntilTurn &&
            !halfPyramid && maxBlocks <= 0 &&
            !useKhufuCourseHeights && !useKhafreCourseHeights &&
            rh > 2)
        {
            lhPhys = new double[6, rh - 2];
            lhBuild = new double[6, rh - 2];
            // Reset physical moments and the five inclined segments.
            lhMoment = new double[rh - 2];
            lhTop = new double[5];
            lhCot = new double[5];
        }

        // Keep the pyramid geometry consistent across ramp methods.
        if (useEffectivePyramidInclination &&
            selectedPyramid == PyramidType.Khufu &&
            !useKhufuCourseHeights &&
            BaseSize > 0f && Height > 0f)
        {
            pyramid_inclination_tg = 2f * Height / BaseSize;
            PyramidInclination = Mathf.Atan(pyramid_inclination_tg)
                * Mathf.Rad2Deg;
        }

        float rampInclinationRadians = RampInclination * Mathf.Deg2Rad;
        ramp_total_length = Height / Mathf.Sin(rampInclinationRadians);

        // base on base size
        GameObject base_cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        base_cube.name = "Base";
        base_cube.isStatic = true;
        base_cube.transform.position = objParent.transform.position + new Vector3(0, -0.5f, 0);
        base_cube.transform.parent = objParent.transform;
        base_cube.transform.localScale = new Vector3(BaseSize, 1.0f, BaseSize);
        base_cube.GetComponent<MeshRenderer>().enabled = false;

        // look
        if (cam)
        {
            RampTargetMetrics RampTarget;
            RampTarget.IsValid = false;
            if (cameraPositionFace == CameraPositionFace.NorthFace)
                cam.transform.localPosition = new Vector3(-BaseSize * 4 / 5, Height * 3 / 4, -BaseSize * 4 / 5);
            if (cameraPositionFace == CameraPositionFace.EastFace)
                cam.transform.localPosition = new Vector3(BaseSize * 4 / 5, Height * 3 / 4, -BaseSize * 4 / 5);
            if (cameraPositionFace == CameraPositionFace.SouthFace)
                cam.transform.localPosition = new Vector3(BaseSize * 4 / 5, Height * 3 / 4, BaseSize * 4 / 5);
            if (cameraPositionFace == CameraPositionFace.WestFace)
                cam.transform.localPosition = new Vector3(-BaseSize * 4 / 5, Height * 3 / 4, BaseSize * 4 / 5);
            if (cameraPositionFace == CameraPositionFace.InfrontRamp)
            {
                // Integrated ramps use the actual entrance during construction.
                if (DrawUntilRow &&
                    !(rampMethod == RampMethodType.Integrated && optionRamp == 1))
                {
                    RampTarget = CalculateRampTargetMetrics(DrawRow);
                    Debug.Log("Ramp Target Position : " + RampTarget.Position.ToString() + ", Valid : " + RampTarget.IsValid);
                    cam.transform.localPosition = new Vector3(RampTarget.Position.x * 2, RampTarget.Position.y * 2, RampTarget.Position.z * 2);
                    if (RampTarget.IsValid)
                        cam.transform.LookAt(RampTarget.Position);
                    else
                        cam.transform.LookAt(new Vector3(0, 0, 0));
                }
                else
                    cam.transform.localPosition = new Vector3(0, Height * 3 / 4, -(BaseSize / 2 + (Height) / ramp_inclination_tg + 20));
            }
            if (cameraPositionFace == CameraPositionFace.Zenit)
                cam.transform.localPosition = new Vector3(0, Height * 1.5f, 0);
            //cam.transform.localPosition = new Vector3(BaseSize, Height, BaseSize);
            //cam.transform.localPosition = new Vector3(-BaseSize, Height, BaseSize);
            //cam.transform.localPosition = new Vector3(-BaseSize, Height, -BaseSize);
            if (cameraPositionFace != CameraPositionFace.InfrontRamp || !DrawUntilRow)
                cam.transform.LookAt(new Vector3(0, Height / 12, 0));
        }

        OpenLogFiles();

        if (useGPUInstancing && blockManager != null) blockManager.ClearAll();

        // Notchs
        if (notchN1)
        {
            notchN1.SetActive(ShowKhufuNotchs);
        }
        if (notchN2)
        {
            notchN2.SetActive(ShowKhufuNotchs);
        }
        if (notchN3)
        {
            notchN3.SetActive(ShowKhufuNotchs);
        }
        if (CavityC1)
        {
            CavityC1.SetActive(ShowKhufuNotchs);
        }
        if (CavityC2)
        {
            CavityC2.SetActive(ShowKhufuNotchs);
        }

        // Pyramid interior
        if (PyramidInterior)
        {
            PyramidInterior.SetActive(DrawPyramidInterior);
            if (DrawPyramidInterior)
                SetInteriorVisibility(!DrawPyramidInteriorTransparent);
        }

        path_length = 0;

        // hide Pyramide during generation
        if (objParent) objParent.SetActive(false);

        // edge list for each iteration
        if (iterationEdgeMetricsList == null)
        {
            iterationEdgeMetricsList = new List<IterationEdgeMetrics>();
        }
        else
        {
            iterationEdgeMetricsList.Clear();
        }

        // Full pyramid edge calculation from base to apex
        float halfBase = BaseSize / 2f;
        float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
        // Full edge length from corner (bs2, 0, bs2) to apex (0, Height, 0)
        // Use the geometric apex height for spiral edge measurements.
        float edgeHeight = rampMethod == RampMethodType.Spiral && optionRamp == 1
            ? halfBase * pyramid_inclination_tg
            : Height;

        float fullPyramidEdgeLength = Mathf.Sqrt(
            2f * halfBase * halfBase + edgeHeight * edgeHeight);

        // --- 0. DYNAMICALLY CALCULATE TURNING POINTS ---
        if (rampMethod == RampMethodType.Integrated && (Method2Ramp || Method4Ramp))
        {
            Debug.Log("-------------------------------------------------");
            Debug.Log(" Calculating IER turning points based on ramp inclination...");

            // This REPLACES the previous static list
            _ierTurningNodes = CalculateIERTurningPoints();

            Debug.Log($" IER turning points dynamically calculated for {RampInclination}°:");
            foreach (var turn in _ierTurningNodes)
            {
                Debug.Log($"==> {turn.ToString()}");
            }
            Debug.Log("-------------------------------------------------");

            //  Calculate the location of the block terrace ---
            int blocksInTerrace = (int) (minBaseSize2Ramps * minBaseSize2Ramps / (blockwide * blockwide));
            float terraceHeight = FindHeightForTerraceBlockCount(blocksInTerrace);
            int terraceCourse = GetCourseAtHeight(terraceHeight);

            Debug.Log($" A terrace with ~{blocksInTerrace} blocks is located at:");
            Debug.Log($"==> Height: {terraceHeight:F2} m");
            Debug.Log($"==> Course: {terraceCourse}");
            Debug.Log("-------------------------------------------------");

            //  Find the nearest IER turn to that location ---
            TurningPoint nearest = FindNearestIERTurn(terraceHeight);

            if (nearest.Iteration > 0) // Check if a turn was found
            {
                Debug.Log($" The nearest IER turn (iteration) to {terraceHeight:F2} m is:");
                Debug.Log($"==> {nearest.ToString()}");
            }
            else
            {
                Debug.LogWarning($" No IER turning points were found for height {terraceHeight:F2} m.");
            }
            Debug.Log("-------------------------------------------------");

            minBaseSize2Ramps = (int)(Mathf.Sqrt(GetBlockCountForCourse(nearest.Course)) * blockwide);
            Debug.Log($" Adjusted minimum base size for 2-ramps method to: {minBaseSize2Ramps}");
            Debug.Log("-------------------------------------------------");

            // 4-ramps method
            if (Method4Ramp)
            {
                blocksInTerrace = (int)(minBaseSize4Ramps * minBaseSize4Ramps / (blockwide * blockwide));
                terraceHeight = FindHeightForTerraceBlockCount(blocksInTerrace);
                terraceCourse = GetCourseAtHeight(terraceHeight);

                Debug.Log($" A terrace with ~{blocksInTerrace} blocks is located at:");
                Debug.Log($"==> Height: {terraceHeight:F2} m");
                Debug.Log($"==> Course: {terraceCourse}");
                Debug.Log("-------------------------------------------------");

                //  Find the nearest IER turn to that location ---
                nearest = FindNearestIERTurn(terraceHeight);

                // only the first turn ?
                if (minBaseSize4Ramps>BaseSize)
                {
                    nearest.Iteration = 0;
                    nearest.Course = 0;
                    nearest.Height = 0;
                }
                else
                if (nearest.Iteration > 0) // Check if a turn was found
                {
                    Debug.Log($" The nearest IER turn (iteration) to {terraceHeight:F2} m is:");
                    Debug.Log($"==> {nearest.ToString()}");
                }
                else
                {
                    Debug.LogWarning($" No IER turning points were found for height {terraceHeight:F2} m.");
                }
                Debug.Log("-------------------------------------------------");

                minBaseSize4Ramps = (int)(Mathf.Sqrt(GetBlockCountForCourse(nearest.Course)) * blockwide);
                Debug.Log($" Adjusted minimum base size for 4-ramps method to: {minBaseSize4Ramps}");
                Debug.Log("-------------------------------------------------");
            }
        }

        // start generation
        yield return StartCoroutine(compute_size());

        // EMB10A: Export the completed IER course analysis.
        if (exportIEREmbankment &&
            rampMethod == RampMethodType.Integrated &&
            optionRamp == 1 &&
            ierEmbankmentRows.Count > 0)
        {
            ExportIEREmbankment();
        }

        // Store direct GPU matrices grouped by rock prefab.
        var directGPUBlocks = new Dictionary<GameObject, List<Matrix4x4>>();
        int directGPUCount = 0;

        // Materialize deferred blocks before activating pyramid physics.
        if (pendingGPUBlocks.Count > 0)
        {
            Debug.Log($"OPT2D.2 - Deferred blocks: {pendingGPUBlocks.Count:N0}");

            // Collect ramp cutting volumes, including inactive objects.
            var cutVolumes = new List<(Vector3 center,
                Quaternion inverseRotation, Bounds bounds, float verticalExtent)>();

            foreach (var cutter in objParent.GetComponentsInChildren<DeleteObject>(true))
            {
                if (!cutter.TryGetComponent(out BoxCollider box) ||
                    !box.enabled || !box.isTrigger)
                    continue;

                Transform t = box.transform;

                Vector3 size = Vector3.Scale(box.size, t.lossyScale);
                size = new Vector3(Mathf.Abs(size.x),
                    Mathf.Abs(size.y), Mathf.Abs(size.z));

                Vector3 extents = size * 0.5f;

                // Calculate the vertical extent of the rotated cutting volume.
                float verticalExtent =
                    Mathf.Abs(t.right.y) * extents.x +
                    Mathf.Abs(t.up.y) * extents.y +
                    Mathf.Abs(t.forward.y) * extents.z;

                cutVolumes.Add((
                    t.TransformPoint(box.center),
                    Quaternion.Inverse(t.rotation),
                    new Bounds(Vector3.zero, size),
                    verticalExtent));
            }

            int physicalBlocks = 0;

            foreach (var block in pendingGPUBlocks)
            {                
                // Use a conservative bounding sphere for each deferred block.
                float blockRadius = block.scale.magnitude * 0.5f + 0.05f;
                float radiusSquared = blockRadius * blockRadius;

                // Fall back to physical blocks if no cutting volumes were found.
                bool needsCollider = cutVolumes.Count == 0;

                foreach (var volume in cutVolumes)
                {
                    Vector3 delta = block.position - volume.center;

                    // Reject volumes outside the block's vertical range.
                    if (Mathf.Abs(delta.y) > volume.verticalExtent + blockRadius)
                        continue;

                    // Test the block sphere against the oriented cutting volume.
                    Vector3 localPoint = volume.inverseRotation * delta;

                    if (volume.bounds.SqrDistance(localPoint) <= radiusSquared)
                    {
                        needsCollider = true;
                        break;
                    }
                }

                if (needsCollider)
                {
                    // Instantiate only blocks that may intersect a cutting volume.
                    GameObject deferredObj = CreateBlock(
                        block.prefab,
                        block.position,
                        Quaternion.identity,
                        block.scale,
                        block.parent,
                        false);

                    deferredObj.isStatic = true;
                    deferredObj.GetComponent<MeshRenderer>().enabled = false;

                    physicalBlocks++;
                }
                else
                {
                    // Store the world matrix without creating a GameObject.
                    if (!directGPUBlocks.TryGetValue(block.prefab, out var matrices))
                    {
                        matrices = new List<Matrix4x4>();
                        directGPUBlocks.Add(block.prefab, matrices);
                    }

                    matrices.Add(Matrix4x4.TRS(
                        block.position,
                        Quaternion.identity,
                        block.scale));

                    directGPUCount++;
                }
            }

            Debug.Log($"OPT2D.4 - Cutting volumes: {cutVolumes.Count:N0}, " +
                    $"Physical blocks: {physicalBlocks:N0}, " +
                    $"Direct GPU blocks: {directGPUCount:N0}");

            pendingGPUBlocks.Clear();
        }

        // direction
        if (!directionRampsClockwise && objParent)
        {
            //objParent.transform.localScale = new Vector3(-1, 1, 1);
            MirrorHierarchyX(objParent.transform);
        }

        // Show Pyramide after generation
        if (objParent) objParent.SetActive(true);

        if (useGPUInstancing && blockManager != null) blockManager.FinalizeGeneration();

        CloseLogFiles();

        // half pyramid
        if (halfPyramid)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "HalfPyramidCut";
            cube.transform.position = objParent.transform.position + new Vector3(BaseSize / 2, Height / 2, 0);
            cube.transform.localScale = new Vector3(BaseSize, Height, BaseSize);
            cube.isStatic = true;
            cube.AddComponent<DeleteObject>();
            cube.GetComponent<DeleteObject>().CommonGameObject = objParent;
            cube.GetComponent<DeleteObject>().CommonGameObject = objParent;            
            cube.GetComponent<MeshRenderer>().enabled = false;
            cube.GetComponent<BoxCollider>().isTrigger = true;
        }

        // if it is 2 ramps spiral method and the ramp is on the East or West face, we need to orbit the parent object 
        if (objParent && showRamps && Method2Ramp && !Method4Ramp && rampMethod== RampMethodType.Spiral && (SingleRampFaceStart==RampPositionFace.EastFace || SingleRampFaceStart == RampPositionFace.WestFace))
        {
            objParent.transform.Rotate(0f, 90f, 0f, Space.World);
        }

        // Apply final Y-axis rotation if specified
        if (objParent != null && Mathf.Abs(finalRotationAngleY) > 0.001f)
        {
            objParent.transform.Rotate(0f, finalRotationAngleY, 0f, Space.World);            
        }

        if (progressBar) progressBar.Show("Finalizing...");
        yield return null;

        // Instantiate palms and dromer
        if (!exportPyramidObj)
        {
            for (int i = 0; i < 10; i++)
                if (Palm)
                    Instantiate(Palm, objParent.transform.position + new Vector3(BaseSize / 2 + 10.0f + UnityEngine.Random.Range(0, 30), 0, BaseSize / 2 - 10.0f + UnityEngine.Random.Range(0, 30)), Quaternion.identity);
            for (int i = 0; i < 10; i++)
                if (Dromader)
                    Instantiate(Dromader, objParent.transform.position + new Vector3(BaseSize / 2 + 10.0f, 0, -BaseSize / 2 - 10.0f + i * 4), Quaternion.identity);
            if (showEiffel)
                Instantiate(Eiffel, objParent.transform.position + new Vector3(-BaseSize / 2 - 75.0f, 163, -BaseSize / 2 - 75.0f), Quaternion.identity);
            if (showEiffel)
                Instantiate(Eiffel, objParent.transform.position + new Vector3(-BaseSize / 2 - 75.0f, 163, -BaseSize / 2 - 75.0f), Quaternion.identity);
            if (showMan)
            {
                Man.transform.position = objParent.transform.position + new Vector3(BaseSize / 2, 0, BaseSize / 2);
                Man.SetActive(true);
            }
            else
            if (Man)
                Man.SetActive(false);
        }

        if (exportPyramidObj)
            StartCoroutine(ExportObj());

        blocksMidle = new List<GameObject>();
        blocksMidle2 = new List<GameObject>();

        if (progressBar) progressBar.Hide();

        if (cameraPositionFace == CameraPositionFace.InfrontRamp && DrawUntilRow)
        {
            Debug.Log("Ramp Target Position : " + lastRampMidPoint.ToString());
            Vector3 lastRampMidPointCam = GetTargetPositionFromCenter(lastRampMidPoint, BaseSize);
            Debug.Log("Camera Ramp Target Position : " + lastRampMidPointCam.ToString());
            cam.transform.localPosition = lastRampMidPointCam;
            cam.transform.LookAt(lastRampMidPoint);
        }

        // wait physics and end of frame to ensure all is updated
        yield return new WaitForFixedUpdate();
        yield return new WaitForEndOfFrame();

        // Report unique block objects removed by the recessed straight ramp.
        if (rampMethod == RampMethodType.Straight && SetBackStraightRamp)
        {
            Debug.Log($"Arnold ramp - Deleted block objects: {DeletedBlocks:N0}, Unique registered objects: {deletedBlockIds.Count:N0}");
        }

        // Report unique block objects removed by spiral ramps.
        if (rampMethod == RampMethodType.Spiral)
        {
            Debug.Log($"Spiral ramp - Deleted block objects: {DeletedBlocks:N0}, Unique registered objects: {deletedBlockIds.Count:N0}");
        }

        // Report unique block objects removed by internal ramp corners.
        if (rampMethod == RampMethodType.Internal)
        {
            Debug.Log($"Internal ramp - Deleted block objects: {DeletedBlocks:N0}, Unique registered objects: {deletedBlockIds.Count:N0}");
        }

        // Report unique block objects removed by integrated ramps.
        if (rampMethod == RampMethodType.Integrated)
        {
            Debug.Log($"Integrated ramp - Deleted block objects: {DeletedBlocks:N0}, Unique registered objects: {deletedBlockIds.Count:N0}");            
        }

        // After generation, check if we should run the decommissioning animation.
        if (AnimateDecommissioning && DetectedDeletedBlocks.Count > 0)
        {
            yield return StartCoroutine(DecommissionCoroutine());
        }

        isGenerating = false;
        canDrawGPU = true;
        Debug.Log("Pyramid generation complete.");

        Debug.Log("=== PYRAMID ITERATION EDGE SEGMENT ANALYSIS ===");
        Debug.Log($"Full Pyramid Total Edge Length: {fullPyramidEdgeLength:F2} m");

        float accumulatedEdgeLength = 0f;
        foreach (var metric in iterationEdgeMetricsList)
        {
            accumulatedEdgeLength += metric.edgeSegmentLength;
            Debug.Log(metric.ToString());
        }
        Debug.Log($"Accumulated Edge Length across iterations: {accumulatedEdgeLength:F2} m");
        Debug.Log("================================================");

        // Bake static geometry and classify for GPU optimization
        if (isStatic && useGPUInstancing)
        {
            BakeAndClassify(objParent, directGPUBlocks);
            directGPUBlocks.Clear();
            // Hide Pyramide after generation
            //if (objParent) objParent.SetActive(false);
        }

        if (DisplayGameObjectOnFinish)
        {
            DisplayGameObjectOnFinish.SetActive(true);
        }

        if (constructionEffect != null && constructionEffect.isActiveAndEnabled)
        {
            constructionEffect.StartWaiting();
        }

        if (PyramidLogisticsAnimator != null && PyramidLogisticsAnimator.isActiveAndEnabled)
        {
            PyramidLogisticsAnimator.StartWaiting();
        }

        if (OrbitCameraOnFinish && cam != null)
        {
            yield return StartCoroutine(OrbitCameraAroundPyramid());
        }       
    }

    // Start is called before the first frame update
    void Start()
    {
        if (progressBar) progressBar.Hide();

        string baseExportPath = Application.persistentDataPath;

        // Combines the base path with your subfolder name for the
        string fullExportPath = Path.Combine(baseExportPath, exportSubFolder);

        pyramid_inclination_tg = getTanFromDegrees(PyramidInclination);
        ramp_inclination_tg = getTanFromDegrees(RampInclination);
        ramp_inclination_atg = Mathf.Atan(ramp_inclination_tg);
        total_height = 0;
        // Avoid adding an extra course due to floating-point rounding.
        int rh = Mathf.CeilToInt(Height / blockheight - 0.0001f);
        Height = rh * blockheight;
        float rampInclinationRadians = RampInclination * Mathf.Deg2Rad;
        ramp_total_length = Height / Mathf.Sin(rampInclinationRadians);

        // base on base size
        GameObject base_cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        base_cube.name = "Base";
        base_cube.isStatic = true;
        base_cube.transform.position = objParent.transform.position + new Vector3(0, -0.5f, 0);
        base_cube.transform.parent = objParent.transform;
        base_cube.transform.localScale = new Vector3(BaseSize, 1.0f, BaseSize);
        base_cube.GetComponent<MeshRenderer>().enabled = false;

        // look
        if (cam)
        {
            RampTargetMetrics RampTarget;
            RampTarget.IsValid = false;
            if (cameraPositionFace == CameraPositionFace.NorthFace)               
                cam.transform.localPosition = new Vector3(-BaseSize * 4 / 5, Height * 3 / 4, -BaseSize * 4 / 5);
            if (cameraPositionFace == CameraPositionFace.EastFace)
                cam.transform.localPosition = new Vector3(BaseSize * 4 / 5, Height * 3 / 4, -BaseSize * 4 / 5);
            if (cameraPositionFace == CameraPositionFace.SouthFace)
                cam.transform.localPosition = new Vector3(BaseSize * 4 / 5, Height * 3 / 4, BaseSize * 4 / 5);
            if (cameraPositionFace == CameraPositionFace.WestFace)
                cam.transform.localPosition = new Vector3(-BaseSize * 4 / 5, Height * 3 / 4, BaseSize * 4 / 5);
            if (cameraPositionFace == CameraPositionFace.InfrontRamp)
            {
                // Integrated ramps use the actual entrance during construction.
                if (DrawUntilRow &&
                    !(rampMethod == RampMethodType.Integrated && optionRamp == 1))
                {
                    RampTarget = CalculateRampTargetMetrics(DrawRow);
                    Debug.Log("Ramp Target Position : " + RampTarget.Position.ToString() + ", Valid : " + RampTarget.IsValid);
                    cam.transform.localPosition = new Vector3(RampTarget.Position.x * 2, RampTarget.Position.y * 2, RampTarget.Position.z * 2);
                    if (RampTarget.IsValid)
                        cam.transform.LookAt(RampTarget.Position);
                    else
                        cam.transform.LookAt(new Vector3(0, 0, 0));
                }    
                else
                    cam.transform.localPosition = new Vector3(0, Height * 3 / 4, -(BaseSize / 2 + (Height) / ramp_inclination_tg + 20));
            }
            if (cameraPositionFace == CameraPositionFace.Zenit)
                cam.transform.localPosition = new Vector3(0, Height * 1.5f, 0);
            //cam.transform.localPosition = new Vector3(BaseSize, Height, BaseSize);
            //cam.transform.localPosition = new Vector3(-BaseSize, Height, BaseSize);
            //cam.transform.localPosition = new Vector3(-BaseSize, Height, -BaseSize);
            if (cameraPositionFace != CameraPositionFace.InfrontRamp || !DrawUntilRow)
                cam.transform.LookAt(new Vector3(0, Height / 12, 0));
        }

        // generate pyramid
        StartGeneration();
    }

    void Update()
    {
        /*if ((indexblock < 132000) && (numberOfBlocksFinish == 0))
        {
            numberOfBlocks = lastLevelBlocks;
            draw_one_size_level(lastLevel, BaseSize, PathWide, PathSeparation, 0, indexblock);
            indexblock++;
        }*/

        if (!canDrawGPU || isGenerating) return;

        // Dibujamos cada grupo de materiales por separado
        foreach (var entry in gpuBatches)
        {
            Material mat = entry.Key;
            Mesh mesh = materialToMesh[mat];

            foreach (Matrix4x4[] batch in entry.Value)
            {
                Graphics.DrawMeshInstanced(mesh, 0, mat, batch);
            }
        }
    }

    // create Pyramid
    public void CreatePyramid()
    {
        // Notchs
        if (notchN1) notchN1.SetActive(false);
        if (notchN2) notchN2.SetActive(false);
        if (notchN3) notchN3.SetActive(false);
        if (CavityC1) CavityC1.SetActive(false);
        if (CavityC2) CavityC2.SetActive(false);
        // Pyramid interior
        if (PyramidInterior) PyramidInterior.SetActive(false);        

        StartGeneration();
    }


    private float calcAngle(float opposite, float adjacent)
    {
        return Mathf.Atan(opposite / adjacent);
    }

    private float degrees_to_radians(float degrees)
    {
        float pi = Mathf.PI;
        return degrees * (pi / 180);
    }

    private float radians_to_degrees(float radians)
    {
        float pi = Mathf.PI;
        return radians * (180 / pi);
    }

    private float getTanFromDegrees(float degrees)
    {
        return Mathf.Tan(degrees * Mathf.PI / 180);
    }

    public IEnumerator compute_size()
    {
        if (Sequenced)
            isGenerating = true;

        if (showInfoLevel || showInfoLevelDec || showInfoLevelTotal || showInfoRow)
        {
            Debug.Log("Start with : Base size (m) = " + BaseSize + ", Height (m) = " + Height);
            writer.WriteLine("Start with : Base size (m) = " + BaseSize + ", Height (m) = " + Height);
            Debug.Log("Path wide (m) = " + PathWide + ", Separation (m) = " + PathSeparation);
            writer.WriteLine("Path wide (m) = " + PathWide + ", Separation (m) = " + PathSeparation);
            Debug.Log("Pyramid inclination (degrees) = " + PyramidInclination + ", Ramp inclination (degrees) = " + RampInclination);
            writer.WriteLine("Pyramid inclination (degrees) = " + PyramidInclination + ", Ramp inclination (degrees) = " + RampInclination);
            Debug.Log("Pyramid inclination tangent : " + pyramid_inclination_tg + ", Ramp inclination tangent : " + ramp_inclination_tg);
            writer.WriteLine("Pyramid inclination tangent : " + pyramid_inclination_tg + ", Ramp inclination tangent : " + ramp_inclination_tg);

            // --- Logistics and Stephen's model configuration logging ---
            string logistics = $"Logistics - Default hauling mass (kg): {haulingMassPerTrip:F2}; megalith force per puller (N): {forcePerPullerNewtons:F2}";
            Debug.Log(logistics);
            writer.WriteLine(logistics);
            Debug.Log("Logistics - Dynamic Buffer (m) = " + dynamicBuffer + ", Sledge Length (m) = " + sledgeLength);
            writer.WriteLine("Logistics - Dynamic Buffer (m) = " + dynamicBuffer + ", Sledge Length (m) = " + sledgeLength);
            Debug.Log("Logistics - Working Time = " +
                              (WorkingYearMinutes / 60f / 300f).ToString("F1") +
                              " h/day, " +
                              (WorkingYearMinutes / 60f / 300f * 6f).ToString("F1") +
                              " h/week");
            writer.WriteLine("Logistics - Working Time = " +
                             (WorkingYearMinutes / 60f / 300f).ToString("F1") +
                             " h/day, " +
                             (WorkingYearMinutes / 60f / 300f * 6f).ToString("F1") +
                             " h/week");
            Debug.Log("Logistics - Speed (m/s) :, Ramp = " + pullingSpeedRampMetersPerSecond + ", Terrace = " + pullingSpeedTerraceMetersPerSecond);
            writer.WriteLine("Logistics - Speed (m/s) : Ramp = " + pullingSpeedRampMetersPerSecond + ", Terrace = " + pullingSpeedTerraceMetersPerSecond);

            // --- Stephen's Ramp Models Detailed Analysis ---
            if (useStephenMassLimits && (rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Feasible))
            {
                Debug.Log($"=== STEPHEN'S RAMPS MODEL ANALYSIS ({rampMethod}) ===");
                writer.WriteLine($"=== STEPHEN'S RAMPS MODEL ANALYSIS ({rampMethod}) ===");

                // Base puller parameters for workforce calculation
                float baseAngleRad = 7f * Mathf.Deg2Rad;
                float baseFriction = 0.20f;
                int baseMen = 24;
                float baseRequiredForce = massBlock * g * (Mathf.Sin(baseAngleRad) + baseFriction * Mathf.Cos(baseAngleRad));
                float pullForcePerMan = baseRequiredForce / baseMen;

                if (rampMethod == RampMethodType.Spurred)
                {
                    // Evaluate Spurred ramp values at key heights (~20m intervals up to Height)
                    for (float hSample = 20f; hSample <= Height; hSample += 20f)
                    {
                        // Calculate mass using Stephen's equation: M_max(h) = 108 000 * h^(-0.788) kg
                        float massKg = stephenCoefficient * Mathf.Pow(hSample, stephenExponent);

                        // Apply the same ordinary load limit used by HEADWAY.
                        if (limitSpurredHaulingMass && haulingMassPerTrip > 0f)
                            massKg = Mathf.Min(massKg, haulingMassPerTrip);

                        // Calculate required force, team size, and safety distance
                        // Use the steepest ramp encountered along the hauling route.
                        float straightAngleDeg = useStraightRampInclination
                            ? StraightRampInclination
                            : RampInclination;

                        float haulingAngleRad = (UsesStraightTransport(hSample)
                            ? straightAngleDeg
                            : Mathf.Max(straightAngleDeg, RampInclination)) * Mathf.Deg2Rad;

                        float reqForce = massKg * g *
                            (Mathf.Sin(haulingAngleRad) + frictionCoef * Mathf.Cos(haulingAngleRad));

                        // Always provide enough workers to meet the required force.
                        int workers = Mathf.CeilToInt(reqForce / pullForcePerMan);
                        // Stephen's hauling team formation: four or eight workers abreast.
                        int workersPerRow = workers > 100 ? 8 : 4;
                        int rows = Mathf.CeilToInt((float)workers / workersPerRow);
                        // Use Stephen's longitudinal spacing for Spurred teams.
                        float teamLen = rows * spurredRowSpacing;
                        // Apply dynamic buffer if mass deviates from standard massBlock
                        float effectiveBuffer = dynamicBuffer;
                        if (Mathf.Abs(massKg - massBlock) > 0.01f)
                        {
                            effectiveBuffer = bufferMin + (teamBufferFactor * teamLen);
                            if (dynamicBuffer > effectiveBuffer) effectiveBuffer = dynamicBuffer;                            
                        }

                        float safetyDist = teamLen + sledgeLength + effectiveBuffer;

                        // Calculate physics minimum headway (in minutes) based on safety distance and pulling speed
                        float physics_headway_min = (safetyDist / pullingSpeedRampMetersPerSecond) / 60.0f;

                        string logMsg = $"Spurred Ramp @ ~{hSample:F0}m | Hauling Mass: {massKg:F1} kg | Workers: {workers} | Team Length: {teamLen:F1}m | Safety Distance: {safetyDist:F1}m | Ramp Speed: {pullingSpeedRampMetersPerSecond:F2} m/s | Min Headway: {physics_headway_min:F2} min";
                        Debug.Log(logMsg);
                        writer.WriteLine(logMsg);
                    }
                }
                else if (rampMethod == RampMethodType.Feasible)
                {
                    // Evaluate Feasible ramp phases (Initial Straight Limestone, Secondary Spiral, Upper Platform)
                    //float[] sampleHeights = new float[] { internalRampStraightRampHigh / blockheight, Height * 0.5f, Height * 0.9f };
                    string[] phaseNames = new string[] { "Initial Straight Limestone Ramp", "Secondary Spiral Ramp", "Upper Platform" };
                    float[] phaseMasses = new float[] { feasibleInitialStraightRampMaxMass, feasibleSecondarySpiralMaxMass, feasiblePlatformMaxMass };

                    for (int p = 0; p < phaseNames.Length; p++)
                    {
                        float massKg = phaseMasses[p];
                        // Use independent inclinations for the two hauling routes.
                        float phaseAngle = p == 0
                            ? (useStraightRampInclination
                                ? StraightRampInclination
                                : RampInclination) * Mathf.Deg2Rad
                            : Mathf.Atan(feasibleSpiralGradient / 100f);

                        float reqForce = massKg * g *
                            (Mathf.Sin(phaseAngle) + frictionCoef * Mathf.Cos(phaseAngle));

                        int workers = Mathf.CeilToInt(reqForce / pullForcePerMan);
                        int rows = Mathf.CeilToInt(workers / 2f);
                        float teamLen = (rows * 1.5f) - 1.0f;
                        // Apply dynamic buffer if mass deviates from standard massBlock
                        float effectiveBuffer = dynamicBuffer;
                        if (Mathf.Abs(massKg - massBlock) > 0.01f)
                        {
                            effectiveBuffer = bufferMin + (teamBufferFactor * teamLen);
                            if (dynamicBuffer > effectiveBuffer) effectiveBuffer = dynamicBuffer;
                        }

                        float safetyDist = teamLen + sledgeLength + effectiveBuffer;

                        // Calculate physics minimum headway (in minutes) based on safety distance and pulling speed
                        float physics_headway_min = (safetyDist / pullingSpeedRampMetersPerSecond) / 60.0f;

                        string logMsg = $"Feasible Phase: {phaseNames[p]} | Hauling Mass: {massKg:F1} kg | Workers: {workers} | Team Length: {teamLen:F1}m | Safety Distance: {safetyDist:F1}m | Ramp Speed: {pullingSpeedRampMetersPerSecond:F2} m/s | Min Headway: {physics_headway_min:F2} min";
                        Debug.Log(logMsg);
                        writer.WriteLine(logMsg);
                    }
                }
            }
        }

        if (progressBar && !Sequenced)
        {
            if (DrawUntilRow || DrawOnlyRow)
                progressBar.SetMaxProgress(DrawRow);
            else
                progressBar.SetMaxProgress(Height/blockheight);
            progressBar.SetProgress(0, "Starting...");
            yield return null;
        }

        path_length = 0;

        // Prepare the spiral path before calculating block distances.
        spurredPath.Clear();

        spurredTransferDistance = 0f;

        if (UseIndependentSpurredSpiral())
            DrawStraightRamp(true);

        // Reset the mathematical ZigZag geometry before regeneration.
        zzRuns.Clear();

        yield return StartCoroutine(compute_size_level(0, BaseSize, PathWide, PathSeparation, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));

        // Measure the exterior ZigZag fill with and without walking surfaces.
        if (zzRuns.Count > 0)
        {
            // Preserve the physical distribution by course.
            double[] fillRows = ZigVolumes(false, out _, out _);
            double[] totalRows = ZigVolumes(true, out var build, out var moment);

            double fill = fillRows.Sum();
            double total = totalRows.Sum();

            Debug.Log($"ZZ6F fill={fill:F3} " +
                      $"surface={total - fill:F3} " +
                      $"total={total:F3} m3");

            // Export complete ZigZag embankments only.
            if (exportZigZagEmbankment && !DrawOnlyRow &&
                !DrawUntilRow && !DrawUntilTurn && maxBlocks <= 0 &&
                zzRuns.Count == ZigLastLevel + 1)
            {
                ExportZigZagEmbankment(fillRows, totalRows, build, moment);
            }
        }

        // Use the accumulated volume of the constructed frustums.
        if ((rampMethod == RampMethodType.Straight ||
            (rampMethod == RampMethodType.Spiral && optionRamp == 1))
            && DrawUntilRow && iterationEdgeMetricsList.Count > 0)
        {
            var lastMetric = iterationEdgeMetricsList[iterationEdgeMetricsList.Count - 1];
            PyramidVolume = lastMetric.cumulativeVolume;

            Debug.Log($"Pyramid volume calculated up to the row {DrawRow} (Height: {lastMetric.maxHeight:F2}m): {PyramidVolume:N2} m³");
        }
        else if (DrawUntilRow && DrawRow > 0)
            CalculateVolumeUntilRow(DrawRow);
        else
            CalculateTotalVolume();
        if ((rampMethod == RampMethodType.Straight) && DrawUntilRow)
        {
            DrawStraightRamp();
        }
        if (rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
        {
            DrawStraightRamp();
        }
        if (rampMethod == RampMethodType.Internal)
        {
            // 40 meters frontal ramp
            if (DrawUntilRow && DrawRow< internalRampStraightRampHigh / blockheight)
                DrawStraightRamp();
            SetPyramidTransparency(pyramidTransparency);
        }

        // EMB6A: Validate the exterior volume distribution.
        // Export the Feasible secondary ramp independently.
        if (spiralVolume != null &&
            rampMethod == RampMethodType.Feasible)
        {
            try
            {
                ExportFeasibleSpiral();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("EMB11B.1: " + ex.Message);
            }
        }
        else if (spiralVolume != null &&
                rampMethod == RampMethodType.Spiral)
        {
            double total = spiralVolume.Sum();

            double mean = total > 0
                ? spiralMoment.Sum() / total : 0;

            Debug.Log($"EMB6A: segments={spiralEmbankmentCount}, rows={spiralVolume.Length}, " +
                $"assigned={total:F6}, outside={spiralOutside:F6}, " +
                $"net={spiralNetVolume:F6}, mean={mean:F4} m");

            // EMB6B: Export the completed Spiral distribution.
            try
            {
                ExportSpiralEmbankment(total);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("EMB6B: " + ex.Message);
            }
        }

        if (showInfoLevel || showInfoLevelDec || showInfoLevelTotal || showInfoRow)
        {
            Debug.Log("Total length : " + path_length + ", Total block distance : " + totalLength + ", Total block force : " + totalForce + ", Total block force ramp : " + totalForceRamp + ", % force ramp : " + (totalForce > 0.0 ? totalForceRamp * 100.0 / totalForce : 0.0));

            // EMB16A: Report the combined exterior embankment volume.
            if (rampMethod == RampMethodType.Lehner &&
                spiralEmbankmentCount > 0)
            {
                double removed = spiralGrossVolume - spiralNetVolume;

                double percentage = PyramidVolume > 0f
                    ? 100.0 * spiralNetVolume / PyramidVolume
                    : 0.0;

                string lehnerReport =
                    $"EMB16D Lehner: " +
                    $"segments={spiralEmbankmentCount}, " +
                    $"gross={spiralGrossVolume:F2} m3, " +
                    $"intrusion={removed - lehnerOverlap:F2} m3, " +
                    $"overlap={lehnerOverlap:F2} m3, " +
                    $"exterior={spiralNetVolume:F2} m3, " +
                    $"ratio={percentage:F4}%";

                Debug.Log(lehnerReport);
                writer.WriteLine(lehnerReport);
            }

            writer.WriteLine("Total length : " + path_length + ", Total block distance : " + totalLength + ", Total block force : " + totalForce + ", Total block force ramp : " + totalForceRamp + ", % force ramp : " + (totalForce > 0.0 ? totalForceRamp * 100.0 / totalForce : 0.0));

            writer.WriteLine("=== PYRAMID COMPREHENSIVE ITERATION ANALYSIS ===");

            // Report accumulated spiral embankment measurements.
            if (rampMethod == RampMethodType.Spiral && spiralEmbankmentCount > 0)
            {
                double removedVolume = spiralGrossVolume - spiralNetVolume;

                double volumePercentage = PyramidVolume > 0f
                    ? spiralNetVolume * 100.0 / PyramidVolume
                    : 0.0;

                string spiralReport =
                    $"=== SPIRAL EMBANKMENT ANALYSIS ===\n" +
                    $"Ramp segments: {spiralEmbankmentCount}\n" +
                    $"Gross volume: {spiralGrossVolume:N2} m³\n" +
                    $"Removed volume: {removedVolume:N2} m³\n" +
                    $"Estimated exterior layer volume: {spiralNetVolume:N2} m³\n" +
                    $"Relative to pyramid volume: {volumePercentage:N2} %";

                Debug.Log(spiralReport);
                writer.WriteLine(spiralReport);
            }

            // Combine the straight and secondary spiral embankment volumes.
            if (rampMethod == RampMethodType.Feasible &&
                optionRamp == 1 && spiralEmbankmentCount > 0)
            {
                double straightVolume = EmbankmentVolume;
                // Include the exterior volume of horizontal landing supports.
                double combinedVolume = straightVolume
                    + spiralNetVolume + feasibleCornerVolume;

                double volumePercentage = PyramidVolume > 0f
                    ? combinedVolume * 100.0 / PyramidVolume
                    : 0.0;

                string feasibleReport =
                    $"=== FEASIBLE EMBANKMENT ANALYSIS ===\n" +
                    $"Straight embankment volume: {straightVolume:N2} m³\n" +
                    $"Secondary spiral segments: {spiralEmbankmentCount}\n" +
                    $"Secondary gross volume: {spiralGrossVolume:N2} m³\n" +
                    $"Secondary intrusion: {spiralGrossVolume - spiralNetVolume:N2} m³\n" +
                    $"Secondary exterior volume: {spiralNetVolume:N2} m³\n" +
                    $"Corner supports: {feasibleCornerCount}\n" +
                    $"Corner exterior volume: {feasibleCornerVolume:N2} m³\n" +
                    $"Combined embankment volume: {combinedVolume:N2} m³\n" +
                    $"Relative to pyramid volume: {volumePercentage:N2} %";

                EmbankmentVolume = (float)combinedVolume;

                Debug.Log(feasibleReport);
                writer.WriteLine(feasibleReport);
            }

            float accumulatedEdgeLength = 0f;
            float totalCalculatedVolume = 0f;

            foreach (var metric in iterationEdgeMetricsList)
            {
                accumulatedEdgeLength += metric.edgeSegmentLength;
                totalCalculatedVolume += metric.levelVolume;

                // Write each iteration's formatted metrics line into the txt file
                writer.WriteLine(metric.ToString());
            }

            writer.WriteLine($"Total Accumulated Edge Length: {accumulatedEdgeLength:F2} m");
            writer.WriteLine($"Sum of modeled frustum volumes: {totalCalculatedVolume:N0} m³");
            // Report the net structural stone volume with the Arnold channel open.
            if (ArnoldNetStoneVolume > 0.0)
            {
                string arnoldVolumeLog =
                    $"Arnold net stone volume (open channel): {ArnoldNetStoneVolume:N2} m³";

                Debug.Log(arnoldVolumeLog);
                writer.WriteLine(arnoldVolumeLog);
            }
            writer.WriteLine("=================================================");
            writer.Flush();
        }

        if (Sequenced)
            isGenerating = false;
    }

    private bool UsesStraightTransport(float absoluteHeight)
    {
        switch (rampMethod)
        {
            case RampMethodType.Straight:
                return true;
            case RampMethodType.Internal:
                return false;
            case RampMethodType.Feasible:
                return absoluteHeight <= MaxHeightStraightRamp;
            case RampMethodType.Spurred:
                return absoluteHeight <= MaxHeightStraightRamp;
            default:
                return false;
        }
    }

    private static float SegmentInclinationRadians(Vector3 start, Vector3 end)
    {
        Vector3 delta = end - start;
        float horizontal = new Vector2(delta.x, delta.z).magnitude;
        return Mathf.Atan2(delta.y, horizontal);
    }

    private IEnumerator compute_size_level(int level, float base_size, float path_wide, float separation, float height,
            float old_length, float beforeBlocks, double beforeDistance, double beforeForce,
            double force_old_length, double force_old_vert, double force_old_horiz,
            int row, float old_length_spiral, int real_level, float previousRampWork = 0f,
            float previousMaxAngle = 0f,
            int blockant = 0, double distant = 0, double forceant = 0,
            float feasibleTransferDistance = 0f,
            Vector3? ierLiftOrigin = null, float dunhamStart = 0f)
    {
        if (DrawUntilRow && row > DrawRow)
        {
            yield break;            
        }

        if (DrawUntilTurn && level >= DrawTurn)
        {
            yield break;
        }

        if (height > Height)
        {
            Debug.Log("Good solution! Total height: " + total_height);
            writer.WriteLine("Total height: " + total_height);
            yield break;
        }

        if (rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.ZigZag || rampMethod == RampMethodType.Lehner)
        {
            Method16Ramp = false;
            Method8Ramp = false;
            Method4Ramp = false;
            Method2Ramp = false;
        }

        bool zigLift = rampMethod == RampMethodType.ZigZag &&
                real_level > ZigLastLevel;

        if (zigLift)
        {
            // Only reuse a completed external run with uniform courses.
            if (optionRamp != 1 || zzRuns.Count != ZigLastLevel + 1 ||
                path_wide != 0f || separation != 0f || blockheight <= 0f ||
                (selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) ||
                (selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights))
                yield break;

            // The stored endpoint already includes alternating travel.
            int face = ((int)SingleRampFaceStart + 2) % 4;

            Vector3 end = zzRuns[ZigLastLevel].b;

            if (face % 2 != 0)
                end.z = -end.z;

            ierLiftOrigin = Quaternion.Euler(0f, face * 90f, 0f) * end;            
        }

        // LH9: Reuse auxiliary lifting after the fourth completed wrap.
        bool lehnerLift = rampMethod == RampMethodType.Lehner &&
            real_level > 4 && ierLiftOrigin.HasValue;

        bool auxiliaryLift = zigLift || lehnerLift;

        // Dynamic slope assignment for Lehner's method across turns
        if (rampMethod == RampMethodType.Lehner && !lehnerLift)
        {
            if (real_level == 0)
                RampInclination = lehnerInitialSlope*2; // Initial approach / lower section
            else if (real_level == 1)
                RampInclination = lehnerInitialSlope; // Initial approach / lower section
            else if (real_level == 2)
                RampInclination = lehnerWestSlope;    // West side turns
            else if (real_level == 3)
                RampInclination = lehnerMidSlope;     // Intermediate turns
            else if (real_level == 4)
                RampInclination = lehnerFinalSlope;   // Up near the apex
            else
            {
                Debug.Log("Final Lehner solution: " + total_height);
                writer.WriteLine("Final Lehner solution: " + total_height);
                yield break;
            }

            // Recalculate tangents based on the new dynamic inclination
            ramp_inclination_tg = getTanFromDegrees(RampInclination);
            ramp_inclination_atg = Mathf.Atan(ramp_inclination_tg);
        }

        //float h = base_size * ramp_inclination_tg;  // height
        float h = base_size * ramp_inclination_tg * pyramid_inclination_tg / (ramp_inclination_tg + pyramid_inclination_tg);
        // control max Height
        if (total_height+ h > Height)
        {
            h = Height - total_height;
        }
        // divide by height of block
        int ch = Mathf.RoundToInt(h / blockheight);
        h = ch * blockheight; // adjust

        if (auxiliaryLift)
        {
            // Reserve two courses for the visual capstone.
            ch = Mathf.Max(0,
                Mathf.RoundToInt(Height / blockheight) - 2 - row);

            if (DrawUntilRow)
                ch = Mathf.Min(ch, DrawRow + 1 - row);

            h = ch * blockheight;

            if (ch > 0)
                Debug.Log($"Lift {rampMethod} start={height:F2} end={height + h:F2} " +
                        $"rows={ch} ramp={(lehnerLift ? old_length_spiral : old_length):F3}");
        }
        // Fit each trimmed ZigZag run to the closest whole-course angle.
        else if (rampMethod == RampMethodType.ZigZag && optionRamp == 1 &&
                    zigZagLandingSize > 0f && path_wide == 0f && separation == 0f &&
            !(selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) &&
            !(selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights) &&
            blockheight > 0f && pyramid_inclination_tg > 0f)
        {
            float half = base_size * 0.5f;
            float offset = Mathf.Max(0f, zigZagOffsetMetres);

            // The first segment starts directly at ground level.
            float startZ = real_level == 0
                ? half + offset
                : half - zigZagLandingSize;

            bool last = real_level == ZigLastLevel;

            int bestRows = 0;
            float bestError = float.PositiveInfinity;

            // Evaluate complete courses using the actual landing geometry.
            for (int n = 1; startZ > 0f; n++)
            {
                float rise = n * blockheight;

                // Prevent the segment from exceeding the pyramid height.
                if (height + rise > Height + 0.0001f)
                    break;

                float inset = rise / pyramid_inclination_tg;
                float endHalf = half - inset;

                // Preserve the existing minimum geometric limits.
                if (endHalf < rise * 0.25f)
                    break;

                // Reserve enough space for the next landing.
                if (!last && endHalf <= zigZagLandingSize)
                    break;

                // Account for the incoming and outgoing lane separation.
                float dx = last
                    ? inset
                    : inset - ZigLaneSpacing;

                float dz = startZ + (last
                    ? endHalf + offset
                    : endHalf - zigZagLandingSize);

                // Calculate the actual horizontal run and inclination.
                float run = Mathf.Sqrt(dx * dx + dz * dz);

                float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;

                float error = Mathf.Abs(angle - RampInclination);

                if (error >= bestError)
                    continue;

                bestError = error;
                bestRows = n;
            }

            // Stop safely if no valid segment can be constructed.
            if (bestRows == 0)
            {
                Debug.LogWarning(
                    $"ZigZag: no valid run at {height:F2} m.");
                yield break;
            }

            // Apply the selected whole-course height.
            ch = bestRows;
            h = ch * blockheight;
        }

        // LH3: Fit each Lehner wrap to the closest whole-course angle.
        if (rampMethod == RampMethodType.Lehner && optionRamp == 1 &&
            !lehnerLift && real_level > 0 && blockheight > 0f && pyramid_inclination_tg > 0f &&
            path_wide == 0f && separation == 0f &&
            !(selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) &&
            !(selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights))
        {
            // Use the external ramp centreline dimensions.
            float side = base_size + (blockwide + 1f) * spiralRampSeparation;
            float bestError = float.PositiveInfinity;
            int maxRows = Mathf.FloorToInt((Height - height) / blockheight);

            for (int n = 1; n <= maxRows; n++)
            {
                float rise = n * blockheight;
                float inset = rise / pyramid_inclination_tg;

                if (2f * inset >= base_size)
                    break;

                // Calculate the horizontal projection between corners.
                float run = new Vector2(side - inset, inset).magnitude;
                float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
                float error = Mathf.Abs(angle - RampInclination);

                if (error >= bestError)
                    break;

                bestError = error;
                ch = n;
            }

            // Apply the selected whole-course height.
            h = ch * blockheight;
        }

        // SP6C: Fit a 1:8 external spiral grade using whole courses.
        bool fitDunham = useDunhamGrade && rampMethod == RampMethodType.Spiral &&
            optionRamp == 1 && Method4Ramp && !Method2Ramp &&
            !Method8Ramp && !Method16Ramp && !MethodInsideRamp &&
            !useKhufuCourseHeights && !useKhafreCourseHeights &&
            path_wide == 0f && separation == 0f;

        float dunhamEnd = 0f;

        if (fitDunham)
        {
            float offset = 0.5f * (blockwide + 1f) * spiralRampSeparation;

            if (level == 0)
                dunhamStart = base_size * 0.5f + offset;

            // Keep the closest feasible turn to the nominal offset.
            double best = double.PositiveInfinity;
            int count = Mathf.RoundToInt((Height - height) / blockheight);

            for (int n = 1; n <= count; n++)
            {
                double rise = n * (double)blockheight;
                double run = 8.0 * rise;

                // Solve the horizontal distance between consecutive corners.
                double endSq = 0.5 * run * run
                    - (double)dunhamStart * dunhamStart;

                if (endSq <= 0.0)
                    continue;

                double end = Math.Sqrt(endSq);

                double halfSide = base_size * 0.5
                    - rise / pyramid_inclination_tg;

                if (halfSide <= 0 || end >= dunhamStart)
                    break;

                // Keep the ramp centreline outside the pyramid.
                double gap = end - halfSide;

                if (gap < 0.5 * holeWide * blockwide)
                    continue;

                double error = Math.Abs(gap - offset);

                if (error >= best)
                    continue;

                best = error;
                dunhamEnd = (float)end;
                ch = n;
            }

            if (dunhamEnd <= 0f)
            {
                Debug.LogError($"SP6C: No feasible 1:8 turn at level {level}.");
                yield break;
            }

            h = ch * blockheight;
        }

        //float sep = h / pyramid_inclination_tg; // separation
        // Use the rounded construction height to preserve the pyramid slope.
        // Use the actual rounded course height to calculate the setback.
        // Use the rounded course height for the pyramid setback.
        float sep = (rampMethod == RampMethodType.Straight ||
            ((rampMethod == RampMethodType.Spiral ||
              rampMethod == RampMethodType.Internal ||
              rampMethod == RampMethodType.ZigZag ||
              rampMethod == RampMethodType.Spurred ||
              rampMethod == RampMethodType.Lehner ||
              rampMethod == RampMethodType.Feasible) && optionRamp == 1))
            ? h / pyramid_inclination_tg
            : base_size * ramp_inclination_tg / (ramp_inclination_tg + pyramid_inclination_tg);

        float currentCourseHeight = blockheight;
        // Preserve a constant face slope using the adjusted pyramid height.
        if (rampMethod == RampMethodType.Integrated &&
            Height > 0f)
        {
            sep = h * BaseSize / (2f * Height);
        }
        float setbackKhufuCourseHeights = 0.0f;
        // uses thickness from Khufu courses
        if ((selectedPyramid==PyramidType.Khufu && useKhufuCourseHeights) || (selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights))
        {
            sep = 0;
            // Now, calculate the *actual* total height of this level by summing the real course heights.
            float h1 = 0;
            float h_course = 0;
            int last_i = 0;
            for (int i = 0; i < 10000 ; i++)
            {
                last_i = i;
                h_course = GetBlockHeightForRow(row + i); // default height
                h1 += h_course;
                setbackWide = h_course / Mathf.Tan(degrees_to_radians(PyramidInclination));
                setbackKhufuCourseHeights += setbackWide;
                if (DrawUntilRow && row > DrawRow || h1>h)
                {
                    if (h1 > h)
                    {
                        ch = last_i+1;
                        //h_course = GetBlockHeightForRow(row + last_i);
                        //h1 -= h_course;
                        //setbackWide = h_course / Mathf.Tan(degrees_to_radians(PyramidInclination));
                        //setbackKhufuCourseHeights -= setbackWide;
                    }
                    break;
                }
            }            
            h = h1;
            sep = setbackKhufuCourseHeights;
        }

        // Preserve the original iteration geometry for individual block placement.
        int plannedCourses = ch;
        float plannedHeight = h;
        float plannedSetback = sep;

        // Limit the final straight ramp iteration to the requested number of courses.
        if (rampMethod == RampMethodType.Straight && DrawUntilRow && row + ch > DrawRow + 1)
        {
            ch = DrawRow + 1 - row;
            h = ch * blockheight;
            sep = plannedSetback * ch / plannedCourses;

            // Use the actual course thicknesses when historical heights are enabled.
            if ((selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) ||
                (selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights))
            {
                h = GetHeightAtCourse(row + ch) - GetHeightAtCourse(row);
                sep = h / pyramid_inclination_tg;
            }
        }

        total_height += h;
        float heightGranite = 0;
        setbackWide = currentCourseHeight / Mathf.Tan(degrees_to_radians(PyramidInclination));

        GameObject lastCubeDrawn = null;
        int numberOfBlocksX = 0;
        int numberOfBlocksZ = 0;
        int lastNumberOfBlockDrawnX = -1;
        int lastNumberOfBlockDrawnZ = -1;

        GameObject iter_gameObject = new GameObject();
        iter_gameObject.name = "Iter_" + level;
        iter_gameObject.transform.parent = objParent.transform;
        iter_gameObject.isStatic = isStatic;
        if (Sequenced)
            iter_gameObject = objParent;

        if (h < blockheight/2)
        {
            // Report the remaining height when the next ramp yields no full course.
            float remaining = Mathf.Max(0f, Height - height);
            string stopMessage = $"No full course fits this iteration. Height: {height:F3} m, remaining: {remaining:F3} m, top side: {base_size:F3} m.";
            Debug.Log(stopMessage);
            writer.WriteLine(stopMessage);

            if (showInfoLevel)
                writer.WriteLine("Total height: " + total_height);

            // Place a visual capstone on the final modeled platform.
            if ((rampMethod == RampMethodType.Integrated || auxiliaryLift) &&
                !DrawUntilRow && !DrawOnlyRow && !DrawUntilTurn &&
                !halfPyramid && !Sequenced && !isRigidBody &&
                level > 0 && remaining > 0f &&
                remaining <= 2f * blockheight + 0.0001f &&
                piramidon && piramidon.TryGetComponent(out BoxCollider box))
            {
                Vector3 size = box.size;

                GameObject cap = Instantiate(
                    piramidon,
                    objParent.transform.position + Vector3.up * height,
                    Quaternion.Euler(-90f, 0f, 0f));

                cap.transform.localScale = new Vector3(
                    base_size / size.x,
                    base_size / size.y,
                    remaining / size.z);

                cap.transform.SetParent(objParent.transform, true);
            }

            yield break;
        }

        float new_base_size = base_size - 2 * path_wide - 2 * separation - 2 * sep;  // new base size

        if (auxiliaryLift ? new_base_size <= 0f : new_base_size < h / 2)
        {
            if (height + h > Height)
                Debug.Log("Good solution! Total height: " + total_height);
            else
                Debug.Log("Bad solution! Total height: " + total_height);
            if (showInfoLevel)
                writer.WriteLine("Total height: " + total_height);
            yield break;
        }

        float bs2 = base_size / 2;
        // Use the external ramp centreline for ZigZag transport.
        bool useZigZagLength = rampMethod == RampMethodType.ZigZag &&
                                optionRamp == 1;

        // Use the independent ZigZag centreline offset in metres.
        float rampHalf = useZigZagLength
            ? bs2 + Mathf.Max(0f, zigZagOffsetMetres)
            : bs2;

        Vector3 v0 = new Vector3(rampHalf, 0, rampHalf);
        Vector3 v1 = new Vector3(rampHalf - sep, h, -(rampHalf - sep));

        // Reserve horizontal landing space at both segment ends.
        bool zigTurns = useZigZagLength && zigZagLandingSize > 0f;

        // Reuse the same horizontal path for logistics and diagnostics.
        float zigTurnPath = Mathf.PI * ZigLaneSpacing * 0.5f
                            + Mathf.Max(sledgeLength, blockwide);

        // Accumulate all completed horizontal landing transfers.
        float zigTransfer = zigTurns
            ? Mathf.Min(real_level, ZigLastLevel) * zigTurnPath
            : 0f;

        if (zigTurns)
        {
            // Start at the inner edge of the previous landing.
            if (real_level > 0)
                v0.z = Mathf.Max(0f, bs2 - zigZagLandingSize);

            // Finish at the outer lane of the next landing.
            if (real_level < ZigLastLevel)
            {
                v1.x += ZigLaneSpacing;

                v1.z = -Mathf.Max(0f,
                    bs2 - sep - zigZagLandingSize);
            }
        }

        // Preserve the complete segment geometry for all courses.
        Vector3 zigFrom = v0, zigTo = v1;

        // Register the actual trimmed ZigZag centreline independently of rendering.
        if (zigTurns && !zigLift)
        {
            Vector3 za = zigFrom;
            Vector3 zb = zigTo;

            // Alternate the travel direction on the same pyramid face.
            if (real_level % 2 != 0)
            {
                za.z = -za.z;
                zb.z = -zb.z;
            }

            // Convert local elevations into absolute construction heights.
            za.y += height;
            zb.y += height;

            // Match the ramp width selected for the current segment.
            double zw = (height > heightChangeRampConf
                ? holeWide2 : holeWide) * blockwide;

            zzRuns.Add((za, zb, zw * 0.5, row, row + ch));
        }

        //float length = Mathf.Sqrt(new_base_size * new_base_size + h * h);
        float length = Vector3.Distance(v0, v1);

        // Calculate the straight ramp length increment up to the last requested course.
        if (rampMethod == RampMethodType.Straight)
        {
            int endCourse = DrawUntilRow ? Mathf.Min(row + ch, DrawRow + 1) : row + ch;
            length = GetHeightAtCourse(endCourse) / Mathf.Sin(RampInclination * Mathf.Deg2Rad) - old_length;
        }

        // Preserve the mechanical work of one standard block
        // across completed ramp segments with different inclinations.
        float nextRampWork = previousRampWork;
        float nextMaxAngle = previousMaxAngle;

        // Stop accumulating inclined ramp length above the last IER entrance.
        if (ierLiftOrigin.HasValue)
        {
            length = 0f;
        }
        else if (rampMethod == RampMethodType.Integrated ||
                rampMethod == RampMethodType.ZigZag)
        {
            float horizontal = new Vector2(v1.x - v0.x, v1.z - v0.z).magnitude;
            nextRampWork += massBlock * g * (h + frictionCoef * horizontal);
            // Store the steepest completed ramp angle for subsequent levels.
            // Preserve the existing IER hauling team adjustment.
            if (rampMethod == RampMethodType.Integrated)
                nextMaxAngle = Mathf.Max(previousMaxAngle, SegmentInclinationRadians(v0, v1));
        }

        // spiral / internal ramp calculations
        float length_spiral = 0;
        // Reuse the ZigZag transport geometry for rendering and entry points.
        float base_size_spiral = useZigZagLength
            ? 2f * rampHalf
            : base_size + (blockwide + 1) * spiralRampSeparation;

        // SP6C: Use the actual starting corner of the ramp centreline.
        if (fitDunham)
            base_size_spiral = 2f * dunhamStart;

        if (rampMethod == RampMethodType.Internal)
            base_size_spiral = base_size - (blockwide + 1) * spiralRampSeparation;
        else if (rampMethod == RampMethodType.Feasible && optionRamp == 1)
            // Position the ramp axis half a ramp width outside each face.
            base_size_spiral = base_size + feasibleSpiralWidth;
        float bs2_spiral = base_size_spiral / 2;
        float sep_spiral = base_size_spiral * ramp_inclination_tg / (ramp_inclination_tg + pyramid_inclination_tg);
        float h_spiral = base_size_spiral * ramp_inclination_tg * pyramid_inclination_tg / (ramp_inclination_tg + pyramid_inclination_tg);
        int ch_spiral = Mathf.RoundToInt(h / blockheight);
        h_spiral = ch_spiral * blockheight; // adjust

        // Calculate the full spiral segment independently of course placement.
        // Share segment geometry between external and internal spiral ramps.
        bool useExternalSpiral = rampMethod == RampMethodType.Spiral && optionRamp == 1;
        // Reuse cumulative segment transport for Lehner.
        bool lehnerTransport = rampMethod == RampMethodType.Lehner && optionRamp == 1;

        // LH5: Reset the transfer before each generation.
        if (lehnerTransport && real_level == 0)
        {
            lehnerCorner = Vector3.zero;
            lehnerTransfer = 0f;
        }

        if (lehnerTransport && real_level == 1)
        {
            // Match the first wrap at its actual starting height.
            lehnerCorner = Quaternion.Euler(0f, (level % 4) * 90f, 0f)
                * new Vector3(bs2_spiral, height, bs2_spiral);

            // LH5D: Place the pivot between two horizontal runs.
            // The current Lehner approach uses EastFace.
            Vector3 incoming = Quaternion.Euler(
                0f, StraightRampYawAngle, 0f) * Vector3.left;

            lehnerExit = Quaternion.Euler(
                0f, (level % 4) * 90f, 0f) *
                new Vector3(
                    -plannedSetback,
                    0f,
                    plannedSetback - base_size_spiral).normalized;

            float arm = 2f;

            // Extend the straight approach beyond the wrapping corner.
            lehnerApproach = lehnerCorner - arm * (incoming + lehnerExit);

            lehnerTransfer = 2f * arm;
        }

        bool useSpiralLength = useExternalSpiral || lehnerTransport ||
                    (rampMethod == RampMethodType.Internal && optionRamp == 1);
        
        // Keep the external spiral ramp parallel to the pyramid faces.
        if (useSpiralLength)
        {
            // SP6C: The ramp and pyramid may have different setbacks.
            sep_spiral = fitDunham
                ? dunhamStart - dunhamEnd
                : plannedSetback;
            h_spiral = plannedHeight;
        }

        // Keep the ZigZag ramp setback consistent with the rounded course height.
        if (rampMethod == RampMethodType.ZigZag && optionRamp == 1)
        {
            sep_spiral = plannedSetback;
            h_spiral = plannedHeight;
        }
       
        float spiralLength = Vector3.Distance(
            new Vector3(bs2_spiral, 0, bs2_spiral),
            new Vector3(bs2_spiral - sep_spiral, h_spiral,
                -(bs2_spiral - sep_spiral)));

        // Use the trimmed inclined segment for ZigZag transport.
        if (zigTurns)
            spiralLength = length;

        // Use the straight approach for the first Lehner segment.
        if (lehnerTransport && real_level == 0)
        {
            float approachAngle = useStraightRampInclination
                ? StraightRampInclination
                : RampInclination;

            spiralLength = plannedHeight /
                Mathf.Sin(approachAngle * Mathf.Deg2Rad);
        }

        // LH9: No additional inclined ramp during auxiliary lifting.
        if (lehnerLift)
            spiralLength = 0f;

        float spiralAngle = auxiliaryLift
                 ? 0f
                 : Mathf.Asin(h_spiral / spiralLength);

        // EMB16F: Store the actual inclination of each Lehner segment.
        if (lhPhys != null && lehnerTransport && !lehnerLift &&
            real_level >= 0 && real_level < 5)
        {
            lhTop[real_level] = (row + ch) * (double)blockheight;

            lhCot[real_level] = 1.0 / Math.Tan(spiralAngle);
        }

        // Limit the final spiral segment to the requested courses
        // while preserving its original inclination.
        if (useSpiralLength && DrawUntilRow && row + ch > DrawRow + 1)
        {
            ch = DrawRow + 1 - row;
            float fraction = (float)ch / plannedCourses;

            total_height -= h;
            h = plannedHeight * fraction;
            total_height += h;

            sep = plannedSetback * fraction;
            spiralLength *= fraction;

            new_base_size = base_size - 2 * path_wide
                - 2 * separation - 2 * sep;
        }

        // EMB6C: Store the effective slope of each Spiral course.
        if (useExternalSpiral && exportSpiralEmbankment && DrawUntilRow &&
            DrawRow >= 0 && ch > 0 && spiralAngle > 0f)
        {
            spiralRunPerRise ??= new double[DrawRow + 1];

            double runPerRise = 1.0 / Math.Tan(spiralAngle);

            for (int k = row; k < row + ch && k <= DrawRow; k++)
                spiralRunPerRise[k] = runPerRise;
        }

        if (showManFinalRamp && level==0)
        { 
             if (MethodInsideRamp)
                Man.transform.position = objParent.transform.position + new Vector3(bs2 - sep - 2, h + 0.5f, -(bs2 - sep - 2));
            else
                 Man.transform.position = objParent.transform.position + v1;
             Man.SetActive(true);

            if (cam)
            {
                cam.transform.localPosition = new Vector3(bs2 - sep + 5, h + 1.8f, -(bs2 - sep + 5));
                cam.transform.LookAt(v1);
            }
        }        

        // Draw pyramid
        //Debug.Log("CH : "+ch);
        float last_sepi = 0, last_length = 0, last_h = 0;
        Vector3 last_v0 = new Vector3(0, 0, 0);
        Vector3 last_v1 = new Vector3(0, 0, 0);
        GameObject obj, lastobj;
        Vector3 scaleChange;
        double distblocks = 0;
        double distblocksramp = 0;
        double forceblocks = 0;
        double forceblocksramp = 0;
        float nbs2 = new_base_size / 2;
        float bw2 = blockwide / 2;
        float bh2 = currentCourseHeight / 2;
        float b1 = useSpiralLength
            ? (base_size - plannedSetback) / plannedCourses
            : (base_size - sep) / ch;
        float bht2 = bh2 / pyramid_inclination_tg;
        float bhtl = Mathf.Sqrt(currentCourseHeight * currentCourseHeight + bht2 * bht2)+0.3f;       
        int biter = 0;
        int num_block_real = 0;
        float inclirampant = 0;
        double forceblocksrow_horiz_total = force_old_horiz;
        double forceblocksrow_vert_total = force_old_vert;
        double forceblocksrow_total_total = force_old_length;
        // Use the configured straight ramp inclination for Feasible transport.
        // Use the dedicated inclination for the straight section.
        float rampInclinationRad =
            ((rampMethod == RampMethodType.Feasible ||
              rampMethod == RampMethodType.Spurred) &&
              useStraightRampInclination
            ? StraightRampInclination
            : RampInclination) * Mathf.Deg2Rad;

        // Calculate the Feasible transport route from the ground
        // through the straight ramp and the secondary spiral ramp.
        bool feasibleTransport = rampMethod == RampMethodType.Feasible
            && optionRamp == 1;

        // Share hybrid transport calculations between Stephen's ramp models.
        bool spurredTransport = rampMethod == RampMethodType.Spurred
            && optionRamp == 1;

        bool hybridTransport = feasibleTransport || spurredTransport;

        float feasibleStraightRise = 0f;
        float feasibleSpiralLength = 0f;
        float feasibleSpiralAngle = 0f;
        float feasibleStraightRate = 0f;
        float feasibleSpiralRate = 0f;

        // Limit Spurred transport to the actual spiral endpoint.
        bool spurredLift = spurredTransport && spurredPath.Count >= 2;

        float spurredTopHeight = spurredLift
            ? spurredPath[spurredPath.Count - 1].y
            : float.PositiveInfinity;

        // Split the iteration into ramp ascent and auxiliary lifting.
        float rampRise = spurredLift
            ? Mathf.Clamp(spurredTopHeight - height, 0f, h)
            : h;

        float spurredLiftRise = h - rampRise;

        if (hybridTransport)
        {
            // Use the same setback as the constructed pyramid.
            // Reserve half a horizontal landing at each end.
            feasibleSpiralLength = Vector3.Distance(
                new Vector3(bs2_spiral, 0f, base_size * 0.5f),
                new Vector3(bs2_spiral - plannedSetback, h,
                    -(base_size * 0.5f - plannedSetback)));

            // Use the independent secondary spiral gradient.
            // Use each model's specific spiral inclination.
            feasibleSpiralAngle = spurredTransport
                ? RampInclination * Mathf.Deg2Rad
                : Mathf.Atan(feasibleSpiralGradient / 100f);

            // Split the segment at the physical spiral entrance.
            feasibleStraightRise = Mathf.Clamp(
                MinHeightSpiralRamp - height, 0f, h);

            // Calculate the horizontal transfer between both ramp axes.
            if (height <= MinHeightSpiralRamp &&
                MinHeightSpiralRamp < height + h)
            {
                float transferProgress = feasibleStraightRise / h;

                Vector3 spiralEntry = new Vector3(
                    bs2_spiral - plannedSetback * transferProgress,
                    0f,
                    base_size * 0.5f - (base_size - plannedSetback)
                    * transferProgress);

                int transferFace = (GetSpiralFace(level) + 3) % 4;

                spiralEntry = Quaternion.Euler(
                    0f, transferFace * 90f, 0f) * spiralEntry;

                float straightSetback =
                    CalculateSetbackForHeight(MaxHeightStraightRamp);

                GetStraightRampOffsets(straightSetback,
                    out float transferFaceOffset,
                    out float transferLateralOffset);

                float straightAngle = useStraightRampInclination
                    ? StraightRampInclination * Mathf.Deg2Rad
                    : rampInclinationRad;

                float transferProjection =
                    (MaxHeightStraightRamp - MinHeightSpiralRamp)
                    / Mathf.Tan(straightAngle);

                float transferYaw = StraightRampYawAngle * Mathf.Deg2Rad;

                Vector3 straightEntry = new Vector3(
                    transferLateralOffset + Mathf.Sin(transferYaw) * transferProjection,
                    0f,
                    transferFaceOffset + Mathf.Cos(transferYaw) * transferProjection);

                straightEntry = Quaternion.Euler(
                    0f, (int)StraightRampFace * 90f, 0f) * straightEntry;

                feasibleTransferDistance =
                    Vector3.Distance(straightEntry, spiralEntry);
            }

            float straightDistance =
                feasibleStraightRise / Mathf.Sin(rampInclinationRad);

            // Calculate inclined distance independently of course rounding.
            float spiralDistance = Mathf.Max(0f, rampRise - feasibleStraightRise)
                / Mathf.Sin(feasibleSpiralAngle);

            // Calculate mechanical work per metre for each ramp.
            feasibleStraightRate = massBlock * g *
                (Mathf.Sin(rampInclinationRad)
                + frictionCoef * Mathf.Cos(rampInclinationRad));

            feasibleSpiralRate = massBlock * g *
                (Mathf.Sin(feasibleSpiralAngle)
                + frictionCoef * Mathf.Cos(feasibleSpiralAngle));

            // Preserve the complete route for the next iteration.
            length_spiral = straightDistance + spiralDistance;

            // Add ideal vertical lifting work above the spiral endpoint.
            nextRampWork = previousRampWork
                + straightDistance * feasibleStraightRate
                + spiralDistance * feasibleSpiralRate
                + massBlock * g * spurredLiftRise;
        }

        if (showInfoLevel)
        {
            // Straight ramps maintain a constant inclination throughout construction.
            float levelRampAngle = rampMethod == RampMethodType.Straight
                ? RampInclination
                : radians_to_degrees(SegmentInclinationRadians(v0, v1));

            // No inclined ramp exists in the final lifting phase.
            if (ierLiftOrigin.HasValue)
                levelRampAngle = 0f;

            // Use the spiral geometry for level reports.
            float logLength = useSpiralLength ? spiralLength : length;
            // Use the accumulated internal ramp distance for level reports.
            float logOldLength = (useSpiralLength ||
                rampMethod == RampMethodType.Internal)
                ? old_length_spiral : old_length;

            if (useSpiralLength)
                levelRampAngle = radians_to_degrees(spiralAngle);

            // Report the combined Feasible transport route.
            if (hybridTransport)
            {
                logLength = length_spiral;
                logOldLength = old_length_spiral;

                // Use the equivalent inclination for mixed iterations.
                levelRampAngle = length_spiral > 0f
                    ? Mathf.Asin(Mathf.Clamp01(rampRise / length_spiral))
                    * Mathf.Rad2Deg
                    : 0f;
            }

            Debug.Log("Level : " + level + " : Height : " + h + " : Block rows : " + ch + ", Separation : " + sep + ", New base size : " + new_base_size + ", Length : " + logLength + ", Ramp inclination : " + levelRampAngle + ", Start height : " + height + ", % total height : " + height * 100 / Height + ", Ramp length : " + logOldLength);
            writer.WriteLine("Level : " + level + " : Height : " + h + " : Block rows : " + ch + ", Separation : " + sep + ", New base size : " + new_base_size + ", Length : " + logLength + ", Ramp inclination : " + levelRampAngle + ", Start height : " + height + ", % total height : " + height * 100 / Height + ", Ramp length : " + logOldLength);
            csviterwriter.WriteLine(level + ";" + h + ";" + ch + ";" + sep.ToString("F2") + ";" + new_base_size.ToString("F2") + ";" + logLength.ToString("F2") + ";" + levelRampAngle.ToString("F2") + ";" + height.ToString("F2") + ";" + (height * 100 / Height).ToString("F2") + ";" + logOldLength.ToString("F2"));
        }

        int row_ori = row;
        float distramprow_last = 0;
        // ramp        
        float a1 = Mathf.Atan(plannedSetback / (base_size - plannedSetback));
        float a2 = Mathf.Atan(plannedHeight / (base_size - plannedSetback));
        setbackKhufuCourseHeights = 0.0f;

        // Use the actual external spiral geometry for iteration angles.
        if (useSpiralLength || useZigZagLength)
        {
            a1 = Mathf.Atan2(sep_spiral, base_size_spiral - sep_spiral);
            a2 = spiralAngle;
        }

        // Preserve the straight approach direction.
        if (lehnerTransport && real_level == 0)
            a1 = StraightRampYawAngle * Mathf.Deg2Rad;

        // Calculate the actual horizontal direction of the trimmed segment.
        if (zigTurns)
            a1 = Mathf.Atan2(
                zigFrom.x - zigTo.x,
                zigFrom.z - zigTo.z);

        // Use the actual three-dimensional inclination of the IER segment.
        if (rampMethod == RampMethodType.Integrated || auxiliaryLift)
        {
            if (ierLiftOrigin.HasValue)
            {
                // No ramp direction or inclination above the final entrance.
                a1 = 0f;
                a2 = 0f;
            }
            else
            {
                a2 = SegmentInclinationRadians(v0, v1);
            }
        }

        // Identify the centered Arnold ramp with constant course heights.
        float arnoldHeight = (DrawRow + 1) * blockheight;

        bool arnoldChannel = rampMethod == RampMethodType.Straight &&
            SetBackStraightRamp && DrawUntilRow &&
            StraightRampFace == RampPositionFace.EastFace &&
            Mathf.Approximately(StraightRampYawAngle, 0f) &&
            Mathf.Approximately(percentageStraightRampPosition, 0f) &&
            !useKhufuCourseHeights && !useKhafreCourseHeights &&
            arnoldHeight < MaxHeightStraightRamp;

        float arnoldWidth = holeWideStraightRamp * blockwide;
        float arnoldStartX = -BaseSize * 0.5f
            + arnoldHeight / pyramid_inclination_tg + arnoldWidth;

        for (int i = 0; i < ch; i++)
        {
            if (progressBar && !Sequenced)
            {
                progressBar.IncProgress("Generating course "+i+ " at iteration " + (level+1));
                yield return null;
            }

            // uses thickness from Khufu courses
            if ((selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) || (selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights))
            {
                currentCourseHeight = GetBlockHeightForRow(row_ori+i);
                bh2 = currentCourseHeight / 2;
                bht2 = bh2 / pyramid_inclination_tg;
                bhtl = Mathf.Sqrt(currentCourseHeight * currentCourseHeight + bht2 * bht2) + 0.3f;
                setbackWide = currentCourseHeight / Mathf.Tan(degrees_to_radians(PyramidInclination));
            }

            GameObject row_gameObject = new GameObject();
            row_gameObject.name = "Course_" + level +"_"+i;
            row_gameObject.transform.parent = iter_gameObject.transform;
            row_gameObject.isStatic = isStatic;
            if (Sequenced)
                row_gameObject = objParent;

            // Keep the original course spacing when the final iteration is truncated.
            float sepi = plannedSetback * i / plannedCourses;
            int bxi = 0;
            float blocksfraction = 0;
            double distblocksrow = 0;
            double distblocksramprow = 0;
            double forceblocksrow = 0;
            double forceblocksrow_horiz = 0;
            double forceblocksrow_vert = 0;
            double forceblocksrow_total = 0;
            double forceblocksramprow = 0;
            float distramprow = 0;
            float incliramprow = 0;
            float forceramprow = 0;
            float totalHeightUpToCurrentCourse = 0;
            float totalHeightUpToCurrentCourseTotal = 0;
            if ((selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) || (selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights))
            {                
                for (int hIndex = 0; hIndex < i; hIndex++)
                {
                    totalHeightUpToCurrentCourse += GetBlockHeightForRow(row_ori + hIndex);
                }
                setbackKhufuCourseHeights += setbackWide;
                sepi = setbackKhufuCourseHeights;
            }
            else
                totalHeightUpToCurrentCourse = i * currentCourseHeight;
            // Calculate absolute course height for hybrid ramp methods.
            if (rampMethod == RampMethodType.Straight ||
                rampMethod == RampMethodType.Internal ||
                rampMethod == RampMethodType.Feasible ||
                rampMethod == RampMethodType.Spurred ||
                rampMethod == RampMethodType.Lehner)
                if ((selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) || (selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights))
                {
                    for (int hIndex = 0; hIndex < row_ori + i; hIndex++)
                    {
                        totalHeightUpToCurrentCourseTotal += GetBlockHeightForRow(hIndex);
                    }
                }
                else
                    totalHeightUpToCurrentCourseTotal = (row_ori + i) * currentCourseHeight;

            v0 = new Vector3(bs2, 0, bs2);
            if (optionRamp == 0)
            {
                v1 = new Vector3(bs2 - sepi, totalHeightUpToCurrentCourse, -(bs2 - sepi));                    
                incliramprow = SegmentInclinationRadians(v0, v1);                  
                distramprow = Vector3.Distance(v0, v1);                
            }
            else
            {
                //v1 = new Vector3(bs2 - sep * (i + 1) / ch, totalHeightUpToCurrentCourse, bs2 - b1 * i);
                v1 = new Vector3(bs2 - sepi, totalHeightUpToCurrentCourse, bs2 - b1 * i);
                if (i > 0)
                {
                    distramprow = Vector3.Distance(v0, v1);
                    incliramprow = SegmentInclinationRadians(v0, v1);                    
                }
                else
                {
                    distramprow = 0;
                    incliramprow = RampInclination * Mathf.Deg2Rad;                   
                }
            }

            // Use the actual external ZigZag segment for partial ascents.
            if (useZigZagLength)
            {
                distramprow = spiralLength * totalHeightUpToCurrentCourse
                              / plannedHeight;

                incliramprow = spiralAngle;

                // Calculate the entry point along the external ramp centreline.
                float zigProgress = totalHeightUpToCurrentCourse / plannedHeight;
                int zigFace = ((int)SingleRampFaceStart + 2) % 4;

                // Interpolate the actual trimmed ramp centreline.
                v1 = Vector3.Lerp(zigFrom, zigTo, zigProgress);

                // Reverse the direction on alternate ramp segments.
                if ((level + zigFace) % 2 != 0)
                    v1.z = -v1.z;

                // Rotate the entry point to the selected pyramid face.
                v1 = Quaternion.Euler(0f, zigFace * 90f, 0f) * v1;
            }

            // Add the work of the current partial segment to the
            // accumulated work of all previous IER ramp segments.
            if (rampMethod == RampMethodType.Integrated ||
                rampMethod == RampMethodType.ZigZag || lehnerLift)
            {
                if (ierLiftOrigin.HasValue)
                {
                    // Preserve the last physical ramp entrance.
                    Vector3 liftOrigin = ierLiftOrigin.Value;

                    float liftHeight = Mathf.Max(0f,
                        height + totalHeightUpToCurrentCourse - liftOrigin.y);

                    // No additional inclined ramp travel.
                    distramprow = 0f;
                    incliramprow = 0f;

                    // Add ideal gravitational lifting work.
                    forceramprow = previousRampWork
                        + massBlock * g * liftHeight;

                    // Measure horizontal transport from the fixed lifting point.
                    v1 = new Vector3(
                        liftOrigin.x,
                        totalHeightUpToCurrentCourse,
                        liftOrigin.z);

                    if (auxiliaryLift)
                    {
                        // Move inward along the stepped corner, then distribute.
                        float halfSide = Mathf.Max(0f, bs2 - sepi);

                        Vector3 corner = new Vector3(
                            Mathf.Sign(v1.x) * halfSide,
                            v1.y,
                            Mathf.Sign(v1.z) * halfSide);

                        // Include completed turns and horizontal lifting transfers.
                        zigTransfer = (zigLift ? ZigLastLevel * zigTurnPath : 0f)
                             + Vector3.Distance(v1, corner);

                        v1 = corner;
                    }
                }
                else
                {
                    forceramprow = previousRampWork + distramprow * massBlock * g
                        * (Mathf.Sin(incliramprow)
                        + frictionCoef * Mathf.Cos(incliramprow));
                }
            }
            last_sepi = sepi;
            last_length = distramprow;
            // LH9: Preserve the full ascent without adding another ramp.
            if (lehnerLift)
                distramprow = old_length_spiral;
            else if (hybridTransport &&
                             !UsesStraightTransport(totalHeightUpToCurrentCourseTotal))
            {
                // Follow the secondary spiral above the straight ramp limit.
                float localStraightRise = Mathf.Min(
                    totalHeightUpToCurrentCourse, feasibleStraightRise);

                float localStraightDistance =
                    localStraightRise / Mathf.Sin(rampInclinationRad);

                // Calculate the actual inclined distance to this course.
                // Separate the local ramp ascent from auxiliary lifting.
                float localRampRise = Mathf.Min(
                    totalHeightUpToCurrentCourse, rampRise);

                float localLiftRise = Mathf.Max(0f,
                    totalHeightUpToCurrentCourse - localRampRise);

                float localSpiralDistance =
                    Mathf.Max(0f, localRampRise - localStraightRise)
                    / Mathf.Sin(feasibleSpiralAngle);

                incliramprow = spurredLift &&
                    totalHeightUpToCurrentCourseTotal > spurredTopHeight
                    ? 0f
                    : feasibleSpiralAngle;               

                // Store the complete transport distance from the ground.
                distramprow = old_length_spiral
                    + localStraightDistance + localSpiralDistance;

                // Preserve the work performed on previous ramp segments.
                // Include only the lifting height within the current iteration.
                forceramprow = previousRampWork
                    + localStraightDistance * feasibleStraightRate
                    + localSpiralDistance * feasibleSpiralRate
                    + massBlock * g * localLiftRise;

                // Use the actual Spurred spiral geometry.
                if (spurredTransport && spurredPath.Count >= 2)
                {
                    v1 = GetSpurredEntryPoint(totalHeightUpToCurrentCourseTotal);
                }
                else
                {
                    float feasibleProgress = totalHeightUpToCurrentCourse / h;

                    v1 = new Vector3(
                        bs2_spiral - plannedSetback * feasibleProgress,
                        totalHeightUpToCurrentCourse,
                        base_size * 0.5f - (base_size - plannedSetback) * feasibleProgress);

                    int feasibleFace = (GetSpiralFace(level) + 3) % 4;
                    v1 = Quaternion.Euler(0f, feasibleFace * 90f, 0f) * v1;
                }
            }
            else if (rampMethod == RampMethodType.Straight ||
                 rampMethod == RampMethodType.Feasible ||
                 rampMethod == RampMethodType.Spurred ||
                 (rampMethod == RampMethodType.Lehner && !lehnerTransport))
            {
                v1 = GetStraightRampTerraceEntryPoint(totalHeightUpToCurrentCourseTotal);
                // Match the mechanical work to the selected straight ramp inclination.
                incliramprow = hybridTransport
                    ? rampInclinationRad
                    : ramp_inclination_atg;
                distramprow = totalHeightUpToCurrentCourseTotal / Mathf.Sin(rampInclinationRad);
                forceramprow = distramprow * massBlock * g *
                    (Mathf.Sin(incliramprow) + frictionCoef * Mathf.Cos(incliramprow));
            }
            else
            if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Internal || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
            {                                   
                float sepi_spiral = sep * i / ch_spiral;
                float b1_spiral = (base_size_spiral - sep_spiral) / ch_spiral;
                Vector3 v0_spiral = new Vector3(bs2_spiral, 0, bs2_spiral);
                Vector3 v1_spiral;
                if (optionRamp == 0)
                {
                    //v1 = new Vector3(bs2 - sepi, totalHeightUpToCurrentCourse, -(bs2 - sepi));
                    v1_spiral = new Vector3(bs2_spiral - sepi_spiral, totalHeightUpToCurrentCourse, -(bs2_spiral - sepi_spiral));
                    incliramprow = SegmentInclinationRadians(v0_spiral, v1_spiral);
                    distramprow = Vector3.Distance(v0_spiral, v1_spiral);
                    forceramprow = (old_length_spiral + distramprow) * massBlock * g * (Mathf.Sin(incliramprow) + frictionCoef * Mathf.Cos(incliramprow));                    
                }
                else
                if (useSpiralLength)
                {
                    // Transport ends at the bottom of the current course.
                    distramprow = spiralLength * i / ch;
                    incliramprow = spiralAngle;

                    // Calculate the work per metre for the current spiral segment.
                    float spiralWorkPerMetre = massBlock * g
                        * (Mathf.Sin(incliramprow)
                        + frictionCoef * Mathf.Cos(incliramprow));

                    // Preserve the work accumulated on previous segments.
                    forceramprow = previousRampWork + distramprow * spiralWorkPerMetre;

                    // Store the completed segment work for the next iteration.
                    if (i == ch - 1)
                        nextRampWork = previousRampWork + spiralLength * spiralWorkPerMetre;

                    // LH7: Preserve the steepest effective Lehner ramp angle.
                    if (lehnerTransport)
                        nextMaxAngle = Mathf.Max(previousMaxAngle, spiralAngle);

                    // Accumulate the segment up to the top of the current course.
                    length_spiral = spiralLength * (i + 1) / ch;

                    if (lehnerTransport)
                    {
                        // Add completed segments only after computing local work.
                        distramprow += old_length_spiral;

                        // Use the straight entrance during the initial approach.
                        if (real_level == 0)
                            v1 = GetStraightRampTerraceEntryPoint(
                                totalHeightUpToCurrentCourseTotal);
                    }
                }
                else
                {
                    //v1 = new Vector3(bs2 - sep * (i + 1) / ch, totalHeightUpToCurrentCourse, bs2 - b1 * i);
                    v1_spiral = new Vector3(bs2_spiral - sep_spiral * (i + 1) / ch_spiral, totalHeightUpToCurrentCourse, bs2_spiral - b1_spiral * i);
                    if (i > 0)
                    {
                        distramprow = Vector3.Distance(v0_spiral, v1_spiral);
                        incliramprow = SegmentInclinationRadians(v0_spiral, v1_spiral);
                        forceramprow = (old_length_spiral + distramprow) * massBlock * g * (Mathf.Sin(incliramprow) + frictionCoef * Mathf.Cos(incliramprow));
                    }
                    else
                    {
                        distramprow = 0;
                        incliramprow = RampInclination * Mathf.Deg2Rad;
                        forceramprow = old_length_spiral * massBlock * g * (Mathf.Sin(incliramprow) + frictionCoef * Mathf.Cos(incliramprow));
                    }
                }
                // the last one
                if (!useSpiralLength && (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner) && (i == ch - 1))
                {
                    v1_spiral = new Vector3(bs2_spiral - sep_spiral * (i + 2) / ch_spiral, totalHeightUpToCurrentCourse, bs2_spiral - b1_spiral * (i+1));
                    distramprow = Vector3.Distance(v0_spiral, v1_spiral);
                    incliramprow = SegmentInclinationRadians(v0_spiral, v1_spiral);
                    forceramprow = (old_length_spiral + distramprow) * massBlock * g * (Mathf.Sin(incliramprow) + frictionCoef * Mathf.Cos(incliramprow));
                }
                // Preserve the corrected spiral segment length.
                if (!useSpiralLength)
                    length_spiral = distramprow;
            }

            last_h = totalHeightUpToCurrentCourse;
            last_v0 = v0;
            last_v1 = v1;

            // Position the camera using the actual IER ramp entrance.
            if (cam && DrawUntilRow && row == DrawRow &&
                cameraPositionFace == CameraPositionFace.InfrontRamp &&
                rampMethod == RampMethodType.Integrated && optionRamp == 1)
            {
                // Match the face rotation used by the ramp drawing methods.
                int cameraFace = (level + (int)SingleRampFaceStart + 2) % 4;

                Quaternion cameraRotation =
                    Quaternion.Euler(0f, cameraFace * 90f, 0f);

                Vector3 cameraEntrance = cameraRotation * v1;
                Vector3 cameraOutward = cameraRotation * Vector3.right;

                // Preserve the final physical entrance during vertical lifting.
                if (ierLiftOrigin.HasValue)
                {
                    cameraEntrance = v1;
                    cameraOutward = new Vector3(
                        v1.x, 0f, v1.z).normalized;
                }

                // Match the mirrored pyramid orientation.
                if (!directionRampsClockwise)
                {
                    cameraEntrance.x *= -1f;
                    cameraOutward.x *= -1f;
                }

                Vector3 cameraTarget = objParent.transform.position
                    + Vector3.up * height + cameraEntrance;

                // Keep a constant viewing distance from the entrance.
                cam.transform.position = cameraTarget
                    + cameraOutward * 20f
                    + Vector3.up * 10f;

                cam.transform.LookAt(cameraTarget);

                Debug.Log($"IER camera target: {cameraTarget:F3}, " +
                          $"Row: {row}, Level: {level}");
            }

            numberOfBlocksX = 0;
            lastNumberOfBlockDrawnX = -1;
            GameObject[] createdObjectsArray = new GameObject[(int) (base_size / blockwide)+1];
            // Use the same local elevation for both endpoints to calculate horizontal transport distances.
            if (rampMethod == RampMethodType.Straight ||
                rampMethod == RampMethodType.Feasible ||
                rampMethod == RampMethodType.Spurred)
                v1.y = totalHeightUpToCurrentCourse;

            // Calculate the internal ramp entry point at the current course.
            // Share the rotating entrance calculation with Lehner.
            if ((rampMethod == RampMethodType.Internal && optionRamp == 1) ||
                (lehnerTransport && !lehnerLift && real_level > 0))
            {
                float progress = (float)i / plannedCourses;

                v1 = new Vector3(
                    bs2_spiral - plannedSetback * progress,
                    totalHeightUpToCurrentCourse,
                    bs2_spiral - (base_size_spiral - plannedSetback) * progress);

                // Rotate the entry point to match the internal ramp face.
                v1 = Quaternion.Euler(0f, (level % 4) * 90f, 0f) * v1;
            }

            // Rotate the terrace entry point to match the active spiral face.
            if (useExternalSpiral && !Method4Ramp && !Method2Ramp)
            {
                v1 = Quaternion.Euler(0f, GetSpiralFace(level) * 90f, 0f) * v1;
            }
            // Determine the available spiral entrances for this course.
            int spiralEntrances = 1;

            if (useExternalSpiral && Method4Ramp && !Method2Ramp)
            {
                if (base_size > minBaseSize2Ramps)
                {
                    spiralEntrances = base_size_spiral > minBaseSize4Ramps ? 4 : 2;

                    // Only the second and fourth entrances remain active.
                    if (spiralEntrances == 2)
                        v1 = new Vector3(v1.z, v1.y, -v1.x);
                }
                else
                {
                    // Fall back to a single rotating entrance.
                    v1 = Quaternion.Euler(0f, GetSpiralFace(level) * 90f, 0f) * v1;
                }
            }

            Vector3 spiralEntry2 = new Vector3(v1.z, v1.y, -v1.x);
            Vector3 spiralEntry3 = new Vector3(-v1.x, v1.y, -v1.z);
            Vector3 spiralEntry4 = new Vector3(-v1.z, v1.y, v1.x);

            // SP6B: Reserve one physical ramp for descending traffic.
            bool useDunhamTraffic = useDunhamReturnRamp &&
                useExternalSpiral && spiralEntrances == 4 &&
                !Method8Ramp && !Method16Ramp &&
                PyramidHeadwayType == PyramidHeadwayType.Four_Ramp;

            // Use three ascending entrances while four IER ramps are available.
            bool useThreeIEREntrances =
                rampMethod == RampMethodType.Integrated &&
                optionRamp == 1 &&
                Method4Ramp && !Method2Ramp &&
                !Method8Ramp && !Method16Ramp &&
                PyramidHeadwayType == PyramidHeadwayType.Four_Ramp &&
                base_size > minBaseSize4Ramps &&
                base_size > minBaseSize2Ramps;

            // Reserve the fourth rotating trajectory for descending traffic.
            // Follow the selected return ramp around the pyramid.
            int ierDescendingEntrance =
                useDunhamTraffic
                ? GetSpiralFace(level)
                : (level + (int)SingleRampFaceStart + 1) % 4;

            // Select the nearest available entrance without allocating arrays.
            float GetHorizontalDistance(Vector3 blockPosition)
            {
                // Exclude the descending entrance from horizontal block distribution.
                if (useThreeIEREntrances || useDunhamTraffic)
                {
                    float ierMinDistance = float.PositiveInfinity;

                    if (ierDescendingEntrance != 0)
                        ierMinDistance = (blockPosition - v1).sqrMagnitude;

                    if (ierDescendingEntrance != 1)
                        ierMinDistance = Mathf.Min(ierMinDistance,
                            (blockPosition - spiralEntry2).sqrMagnitude);

                    if (ierDescendingEntrance != 2)
                        ierMinDistance = Mathf.Min(ierMinDistance,
                            (blockPosition - spiralEntry3).sqrMagnitude);

                    if (ierDescendingEntrance != 3)
                        ierMinDistance = Mathf.Min(ierMinDistance,
                            (blockPosition - spiralEntry4).sqrMagnitude);

                    return Mathf.Sqrt(ierMinDistance);
                }

                if (spiralEntrances == 1)
                {
                    float horizontalDistance = Vector3.Distance(blockPosition, v1);

                    // Include all completed turns once per transported piece.
                    horizontalDistance += zigTransfer;

                    // Include the transfer only for blocks using the secondary spiral.
                    if (feasibleTransport &&
                        !UsesStraightTransport(totalHeightUpToCurrentCourseTotal))
                        horizontalDistance += feasibleTransferDistance;

                    // Add the lateral transfer only once per block using Spurred Spiral.
                    if (spurredTransport && spurredPath.Count >= 2 &&
                        !UsesStraightTransport(totalHeightUpToCurrentCourseTotal))
                        horizontalDistance += spurredTransferDistance;

                    // LH5: Include the horizontal transfer once per upper block.
                    if (lehnerTransport && real_level > 0)
                        horizontalDistance += lehnerTransfer;

                    return horizontalDistance;
                }

                float minDistance = Mathf.Min(
                    (blockPosition - v1).sqrMagnitude,
                    (blockPosition - spiralEntry3).sqrMagnitude);

                if (spiralEntrances == 4)
                {
                    minDistance = Mathf.Min(minDistance,
                        (blockPosition - spiralEntry2).sqrMagnitude);

                    minDistance = Mathf.Min(minDistance,
                        (blockPosition - spiralEntry4).sqrMagnitude);
                }

                return Mathf.Sqrt(minDistance);
            }

            // Track the last combined Z block and its grid coordinates for this course.
            (GameObject block, int x, int z) lastCombinedZ = default;

            // Calculate the channel boundary at the top of this course.
            float arnoldCutX = 0f;

            if (arnoldChannel)
            {
                float topY = (row + 1) * blockheight;
                float halfThickness = 0.125f;

                arnoldCutX = Mathf.Max(
                    arnoldStartX - halfThickness * Mathf.Sin(rampInclinationRad),
                    arnoldStartX + (arnoldHeight - topY
                    - halfThickness / Mathf.Cos(rampInclinationRad))
                    / Mathf.Tan(rampInclinationRad));
            }

            x = -bs2 + sepi + bw2;
            v0 = new Vector3(bs2 - sepi, totalHeightUpToCurrentCourse, -(bs2 - sepi));

            // Enable deferred creation only for supported configurations.
            bool canDeferGPUBlocks =
                useDirectGPUInstancing && useGPUInstancing && isStatic &&
                !isRigidBody && !exportPyramidObj &&
                rampMethod == RampMethodType.Integrated &&
                Method4Ramp && !Method2Ramp &&
                !Method8Ramp && !Method16Ramp &&
                !MethodInsideRamp && directionRampsClockwise &&
                !DrawAll && !DrawCasing && !halfPyramid &&
                !DrawOnlyRow && !DrawUntilRow && !DrawUntilTurn &&
                !DrawGranite && !Sequenced &&
                !Decomisioning && !AnimateDecommissioning &&
                DrawBlocks >= 2 && maxBlocks == 0 &&
                Mathf.Abs(finalRotationAngleY) <= 0.001f;

            while (x < bs2 - sepi - bw2)
            {
                lastCubeDrawn = null;
                numberOfBlocksX++;
                numberOfBlocksZ = 0;
                lastNumberOfBlockDrawnZ = -1;
                z = -bs2 + sepi + bw2;
                lastobj = null;
                while (z < bs2 - sepi - bw2)
                {
                    numberOfBlocksZ++;
                    num_block_real++;
                    obj = null;
                    if ((!DrawOnlyRow || row == DrawRow) &&
                        ((x < -bs2 + sepi + blockwide) || (x > bs2 - sepi - blockwide) || (z < -bs2 + sepi + blockwide) || (z > bs2 - sepi - blockwide) || (DrawUntilRow && row == DrawRow && !isRigidBody) ||
                        (DrawBlocks > 1 && (x < -bs2 + sepi + blockwide * DrawBlocks) || (x > bs2 - sepi - blockwide * DrawBlocks) || (z < -bs2 + sepi + blockwide * DrawBlocks) || (z > bs2 - sepi - blockwide * DrawBlocks))) || 
                        ((rampMethod == RampMethodType.Straight || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner) && DrawUntilRow && SetBackStraightRamp && (MaxHeightStraightRamp> height + bh2 + totalHeightUpToCurrentCourse) && 
                            (((StraightRampFace == RampPositionFace.NorthFace || StraightRampFace == RampPositionFace.SouthFace) && (x < blockwide * holeWideStraightRamp * 1.1f) && (x > -blockwide * holeWideStraightRamp * 1.1f)) || 
                            ((StraightRampFace == RampPositionFace.EastFace || StraightRampFace == RampPositionFace.WestFace) && (z < blockwide * holeWideStraightRamp * 1.1f) && (z > -blockwide * holeWideStraightRamp * 1.1f)))))
                    {
                        int rnd = UnityEngine.Random.Range(0, RockPrefab.Length);
                        if (!halfPyramid || x < 0)
                        {
                            // Keep the last complete X and Z blocks for fractional merging.
                            bool deferBlock = canDeferGPUBlocks &&
                                x + blockwide < bs2 - sepi - bw2 &&
                                z + blockwide < bs2 - sepi - bw2;

                            obj = CreateBlock(RockPrefab[rnd],
                                    objParent.transform.position + new Vector3(
                                        x, height + bh2 + totalHeightUpToCurrentCourse, z),
                                    Quaternion.identity,
                                    new Vector3(blockwide - blockSeparation,
                                        currentCourseHeight, blockwide - blockSeparation),
                                    row_gameObject.transform, deferBlock);
                            // Configure only instantiated blocks.
                            if (obj != null)
                            {
                                // Skip individual block names during static GPU generation unless required.
                                if (isRigidBody || exportPyramidObj || !isStatic || !useGPUInstancing)
                                    obj.transform.name = "Block_" + row + "_" + numberOfBlocksX + "_" + numberOfBlocksZ;
                                /*if (objParent)
                                    obj.transform.parent = objParent.transform;*/
                                obj.isStatic = isStatic || row == 0;
                                obj.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                                if (isRigidBody)
                                {
                                    Rigidbody rb = obj.GetComponent<Rigidbody>();
                                    if (rb)
                                    {
                                        rb.mass = massBlock;
                                        if (row > 0)
                                        {
                                            rb.isKinematic = false;
                                            rb.useGravity = true;
                                        }
                                    }
                                    // fixed Joints
                                    if (useFixedJoints && lastobj && row > 0)
                                    {
                                        FixedJoint fj = obj.AddComponent<FixedJoint>();
                                        fj.connectedBody = lastobj.GetComponent<Rigidbody>();
                                        fj.breakForce = 1000000;
                                        fj.breakTorque = 1000000;
                                    }
                                    GameObject objant = GameObject.Find("Block_" + row + "_" + (numberOfBlocksX - 1) + "_" + numberOfBlocksZ);
                                    if (useFixedJoints && objant && row > 0)
                                    {
                                        FixedJoint fj = obj.AddComponent<FixedJoint>();
                                        fj.connectedBody = objant.GetComponent<Rigidbody>();
                                        fj.breakForce = 1000000;
                                        fj.breakTorque = 1000000;
                                    }
                                    // Raycast to detect GameObjects in that direction
                                    if (row > 0)
                                    {
                                        RaycastHit hit;
                                        if (Physics.Raycast(obj.transform.position, Vector3.down, out hit, currentCourseHeight, blockLayer))
                                        {
                                            Rigidbody otherRb = hit.collider.GetComponent<Rigidbody>();
                                            if (otherRb != null)
                                            {
                                                // Connect the new object with the hit object
                                                FixedJoint fj = obj.AddComponent<FixedJoint>();
                                                fj.connectedBody = otherRb;
                                                fj.breakForce = 1000000;
                                                fj.breakTorque = 1000000;
                                            }
                                        }
                                    }
                                }
                                // internal ramp not to draw blocks in the last terrace
                                if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                                    obj.SetActive(false);
                            }
                            lastobj = obj;
                        }
                        // draw all blocks
                        if (DrawAll && (!halfPyramid || x<0) && lastCubeDrawn && lastNumberOfBlockDrawnZ < numberOfBlocksZ - 1)
                        {
                            GameObject large_cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            large_cube.transform.name = "LargeCube_" + row + "_" + i + "_" + numberOfBlocksX + "_" + numberOfBlocksZ;
                            //large_cube.transform.parent = objParent.transform;
                            large_cube.transform.parent = row_gameObject.transform;
                            large_cube.transform.position = (lastCubeDrawn.transform.position + obj.transform.position) / 2;
                            float distance = Vector3.Distance(lastCubeDrawn.transform.position, obj.transform.position);
                            large_cube.transform.localScale = new Vector3(blockwide-blockSeparation, currentCourseHeight, distance - blockwide - blockSeparation);
                            large_cube.GetComponent<MeshRenderer>().material = m_Material;
                            large_cube.tag = "Block";
                            large_cube.isStatic = isStatic || row == 0;
                            large_cube.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;

                            // internal ramp not to draw blocks in the last terrace
                            if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                                large_cube.SetActive(false);                            

                            if (isRigidBody)
                            {
                                Rigidbody rb = large_cube.AddComponent<Rigidbody>();
                                if (rb)
                                {
                                    rb.mass = massBlock * (numberOfBlocksZ - lastNumberOfBlockDrawnZ);
                                    rb.isKinematic = true;
                                    rb.useGravity = false;                                    
                                }
                                // fixed Joints
                                if (useFixedJoints && lastCubeDrawn && row > 0)
                                {
                                    FixedJoint fj = large_cube.AddComponent<FixedJoint>();
                                    fj.connectedBody = lastCubeDrawn.GetComponent<Rigidbody>();
                                    fj.breakForce = 1000000;
                                    fj.breakTorque = 1000000;

                                    fj = obj.GetComponent<FixedJoint>();
                                    if (fj)
                                        fj.connectedBody = large_cube.GetComponent<Rigidbody>();
                                }
                                // Raycast to detect GameObjects in that direction
                                if (row > 0)
                                {
                                    RaycastHit hit;
                                    if (Physics.Raycast(large_cube.transform.position, Vector3.down, out hit, currentCourseHeight, blockLayer))
                                    {
                                        Rigidbody otherRb = hit.collider.GetComponent<Rigidbody>();
                                        if (otherRb != null)
                                        {
                                            // Connect the new object with the hit object
                                            FixedJoint fj = large_cube.AddComponent<FixedJoint>();
                                            fj.connectedBody = otherRb;
                                            fj.breakForce = 1000000;
                                            fj.breakTorque = 1000000;
                                        }
                                    }                                    
                                }
                                GameObject objant = GameObject.Find("LargeCube_" + row + "_" + i + "_" + (numberOfBlocksX-1) + "_" + numberOfBlocksZ);
                                if (useFixedJoints && objant)
                                {
                                    FixedJoint fj = large_cube.AddComponent<FixedJoint>();
                                    fj.connectedBody = objant.GetComponent<Rigidbody>();
                                    fj.breakForce = 1000000;
                                    fj.breakTorque = 1000000;
                                }
                            }                           
                        }
                        lastNumberOfBlockDrawnZ = numberOfBlocksZ;
                        lastCubeDrawn = obj;
                        numberOfBlocksDrawn++;
                        if (MethodInsideRamp && (!halfPyramid || x < 0) && ((x < -bs2 + sepi + blockwide) || (x > bs2 - sepi - blockwide) || (z < -bs2 + sepi + blockwide) || (z > bs2 - sepi - blockwide)))
                        {
                            if (x < -bs2 + sepi + blockwide)
                            {
                                obj = Instantiate(RockPrefab[rnd], objParent.transform.position + new Vector3(x - bw2 / 2, height + bh2 + totalHeightUpToCurrentCourse, z), Quaternion.identity);
                                obj.transform.localScale = new Vector3(0.5f * blockwide, currentCourseHeight, blockwide);
                            }
                            else
                            if (x > bs2 - sepi - blockwide)
                            {
                                obj = Instantiate(RockPrefab[rnd], objParent.transform.position + new Vector3(x + bw2 / 2, height + bh2 + totalHeightUpToCurrentCourse, z), Quaternion.identity);
                                obj.transform.localScale = new Vector3(0.5f * blockwide, currentCourseHeight, blockwide);
                            }
                            else
                            if (z < -bs2 + sepi + blockwide)
                            {
                                obj = Instantiate(RockPrefab[rnd], objParent.transform.position + new Vector3(x, height + bh2 + totalHeightUpToCurrentCourse, z - bw2 / 2), Quaternion.identity);
                                obj.transform.localScale = new Vector3(blockwide, currentCourseHeight, 0.5f * blockwide);
                            }
                            else
                            if (z > bs2 - sepi - blockwide)
                            {
                                obj = Instantiate(RockPrefab[rnd], objParent.transform.position + new Vector3(x, height + bh2 + totalHeightUpToCurrentCourse, z + bw2 / 2), Quaternion.identity);
                                obj.transform.localScale = new Vector3(blockwide, currentCourseHeight, 0.5f * blockwide);
                            }
                            obj.isStatic = isStatic || row == 0;
                            obj.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                            if (isRigidBody && row > 0)
                            {
                                Rigidbody rb = obj.GetComponent<Rigidbody>();
                                if (rb)
                                {
                                    rb.mass = massBlock;
                                    rb.isKinematic = false;
                                    rb.useGravity = true;
                                }
                            }
                            /*if (objParent)
                                obj.transform.parent = objParent.transform;*/
                            obj.transform.parent = row_gameObject.transform;
                        }
                        if (DrawCasing && (!halfPyramid || x < 0) && ((x < -bs2 + sepi + blockwide) || (z < -bs2 + sepi + blockwide)))
                        {
                            if (lastCubeDrawn)
                                lastCubeDrawn.GetComponent<MeshRenderer>().material = m_Material_Blank;                            
                            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            if (x < -bs2 + sepi + blockwide)
                            {
                                cube.transform.position = objParent.transform.position + new Vector3(x - bw2 - bht2, height + bh2 + totalHeightUpToCurrentCourse, z);
                                cube.transform.localScale = new Vector3(0.1f, bhtl, blockwide);
                                cube.transform.rotation = Quaternion.Euler(0, 0, -(90 - PyramidInclination));
                            }
                            else
                            if (z < -bs2 + sepi + blockwide)
                            {
                                cube.transform.position = objParent.transform.position + new Vector3(x, height + bh2 + totalHeightUpToCurrentCourse, z - bw2 - bht2);
                                cube.transform.localScale = new Vector3(blockwide, bhtl, 0.1f);
                                cube.transform.rotation = Quaternion.Euler(90 - PyramidInclination, 0, 0);
                            }
                            cube.isStatic = true;
                            cube.GetComponent<MeshRenderer>().material = m_Material_Blank;
                            cube.AddComponent<Rigidbody>();
                            cube.GetComponent<Rigidbody>().isKinematic = true;
                            cube.GetComponent<Rigidbody>().useGravity = false;
                            cube.tag = "Block";
                            /*if (objParent)
                                cube.transform.parent = objParent.transform;*/
                            cube.transform.parent = row_gameObject.transform;
                            // internal ramp not to draw blocks in the last terrace
                            if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                                cube.SetActive(false);
                            cube.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                        }
                    }

                    // Exclude channel blocks from transport calculations only.
                    if (arnoldChannel &&
                        Mathf.Abs(z) < (arnoldWidth + blockwide) * 0.5f)
                    {
                        // Include the fractional extension of the last combined X block.
                        float rightEdge = x + bw2;

                        if (x + blockwide >= bs2 - sepi - bw2)
                            rightEdge = bs2 - sepi;

                        if (rightEdge > arnoldCutX)
                        {
                            createdObjectsArray[numberOfBlocksZ] = obj;
                            z += blockwide;
                            continue;
                        }
                    }

                    numberOfBlocks++;
                    bxi++;
                    biter++;
                    v0 = new Vector3(x, totalHeightUpToCurrentCourse, z);
                    var dist_horiz = GetHorizontalDistance(v0);  // Horizontal distance to the current block.
                    z += blockwide;
                    if (rampMethod == RampMethodType.Straight || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                    {
                        distblocksrow += distramprow + dist_horiz;   // distance ramp before + distance ramp + distance block
                        distblocksramprow += distramprow;                          // distance ramp before + distance ramp
                    }
                    else
                    if(rampMethod == RampMethodType.Spiral ||
                        rampMethod == RampMethodType.Internal ||
                        rampMethod == RampMethodType.Feasible ||
                        rampMethod == RampMethodType.Spurred ||
                        rampMethod == RampMethodType.Lehner)
                    {
                        distblocksrow += old_length_spiral + distramprow + dist_horiz;    // distance ramp before + distance ramp + distance block
                        distblocksramprow += old_length_spiral +  distramprow;                          // distance ramp before + distance ramp
                    }
                    else
                    {
                        distblocksrow += old_length + distramprow + dist_horiz;   // distance ramp before + distance ramp + distance block
                        distblocksramprow += old_length + distramprow;                          // distance ramp before + distance ramp
                    }
                    forceblocksrow_horiz += dist_horiz * frictionCoef * massBlock * g;    // force horizontal row
                    forceblocksrow_vert += forceramprow;                                                // force vertical row
                    forceblocksrow_horiz_total += dist_horiz * frictionCoef * massBlock * g; // force row total
                    forceblocksrow_vert_total += forceramprow;
                    forceblocksrow_total += forceramprow + dist_horiz * frictionCoef * massBlock * g;
                    forceblocksrow += forceramprow + dist_horiz * frictionCoef * massBlock * g;
                    forceblocksramprow += forceramprow;
                    forceblocksrow_total_total += forceramprow + dist_horiz * frictionCoef * massBlock * g;

                    if (DrawUntilRow && row == DrawRow)
                        heightGranite = height + bh2 + totalHeightUpToCurrentCourse;
                    // save the object in the array for later use
                    createdObjectsArray[numberOfBlocksZ] = obj;

                    if (maxBlocks > 0 && numberOfBlocks > maxBlocks) break;
                }
                // last block Z
                if ((!DrawOnlyRow || row == DrawRow) && (z != bs2 - sepi) && (!halfPyramid || x < 0))
                {
                    // adapt block size
                    scaleChange = new Vector3(blockwide- blockSeparation, currentCourseHeight, blockwide - blockSeparation);
                    scaleChange.z = bs2 - sepi - (z - bw2);
                    z = z - (blockwide - scaleChange.z) / 2;
                    /*if (i == 0)
                        obj = Instantiate(RockDivPrefab, new Vector3(x, height + bh2 + i * blockheight, z), Quaternion.identity);
                    else*/
                    // Avoid creating temporary blocks that will be merged immediately.
                    int fractionalPrefabZ = UnityEngine.Random.Range(0, RockPrefab.Length);
                    obj = null;

                    if (!lastobj || isRigidBody || !isStatic || !useGPUInstancing)
                    {
                        obj = Instantiate(RockPrefab[fractionalPrefabZ],
                            objParent.transform.position + new Vector3(x, height + bh2 + totalHeightUpToCurrentCourse, z),
                            Quaternion.identity);

                        obj.transform.name = "Block_" + row + "_" + numberOfBlocksX + "_" + numberOfBlocksZ;
                        obj.transform.parent = row_gameObject.transform;
                        obj.transform.localScale = scaleChange;

                        if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                            obj.SetActive(false);

                        obj.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                    }

                    float totalMass = 0;
                    if (isRigidBody)
                    {
                        Rigidbody rb = obj.GetComponent<Rigidbody>();
                        if (rb)
                        {
                            rb.mass = massBlock * scaleChange.z / blockwide;
                            totalMass = rb.mass;
                        }
                    }

                    if (lastobj)
                    {
                        GameObject objnew = Instantiate(RockPrefab[UnityEngine.Random.Range(0, RockPrefab.Length)],
                                    new Vector3(lastobj.transform.position.x,
                                                lastobj.transform.position.y,
                                                lastobj.transform.position.z + scaleChange.z / 2),
                                    Quaternion.identity);
                        objnew.transform.name = "BlockComb_Z_" + row + "_" + numberOfBlocksX + "_" + numberOfBlocksZ;
                        // Keep a direct reference to avoid a scene-wide lookup at the XZ corner.
                        lastCombinedZ = (objnew, numberOfBlocksX, numberOfBlocksZ);
                        objnew.transform.localScale = new Vector3(lastobj.transform.localScale.x, lastobj.transform.localScale.y, lastobj.transform.localScale.z + scaleChange.z);
                        /*if (objParent)
                            objnew.transform.parent = objParent.transform;*/
                        objnew.transform.parent = row_gameObject.transform;
                        // internal ramp not to draw blocks in the last terrace
                        if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                            objnew.SetActive(false);
                        if (DrawCasing)
                            objnew.GetComponent<MeshRenderer>().material = m_Material_Blank;
                        objnew.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;

                        if (isRigidBody)
                        {
                            Rigidbody rb1 = lastobj.GetComponent<Rigidbody>();
                            if (rb1)
                                totalMass += rb1.mass;                            
                        }

                        // delete previous objects
                        if (lastobj) Destroy(lastobj);
                        if (obj) Destroy(obj);
                        /*Rigidbody rb = obj.GetComponent<Rigidbody>();
                        obj.transform.name = obj.transform.name + "_merged1";
                        obj.isStatic = true;
                        rb.isKinematic = true;
                        rb.useGravity = false;
                        rb = lastobj.GetComponent<Rigidbody>();
                        lastobj.transform.name = lastobj.transform.name + "_merged2";
                        lastobj.isStatic = true;
                        rb.isKinematic = true;
                        rb.useGravity = false;*/

                        lastobj = null;
                        obj = objnew;
                    }

                    obj.isStatic = isStatic || row==0;
                    if (isRigidBody)
                    {
                        Rigidbody rb = obj.GetComponent<Rigidbody>();
                        if (rb)
                        {
                            rb.mass = totalMass;
                            //rb.isKinematic = false;
                            //rb.useGravity = true;
                        }
                        // fixed Joints
                        GameObject objant = GameObject.Find("Block_" + row + "_" + numberOfBlocksX + "_" + (numberOfBlocksZ-1));
                        if (useFixedJoints && objant && row > 0)
                        {
                            FixedJoint fj = obj.AddComponent<FixedJoint>();
                            fj.connectedBody = objant.GetComponent<Rigidbody>();
                            fj.breakForce = 1000000;
                            fj.breakTorque = 1000000;
                        }
                        objant = GameObject.Find("BlockComb_Z_" + row + "_" + (numberOfBlocksX-1) + "_" + numberOfBlocksZ);
                        if (useFixedJoints && objant && row > 0)
                        {
                            FixedJoint fj = obj.AddComponent<FixedJoint>();
                            fj.connectedBody = objant.GetComponent<Rigidbody>();
                            fj.breakForce = 1000000;
                            fj.breakTorque = 1000000;
                        }
                        // Raycast to detect GameObjects in that direction
                        if (row > 0)
                        {
                            RaycastHit hit;
                            if (Physics.Raycast(obj.transform.position, Vector3.down, out hit, currentCourseHeight, blockLayer))
                            {
                                Rigidbody otherRb = hit.collider.GetComponent<Rigidbody>();
                                if (otherRb != null)
                                {
                                    // Connect the new object with the hit object
                                    FixedJoint fj = obj.AddComponent<FixedJoint>();
                                    fj.connectedBody = otherRb;
                                    fj.breakForce = 1000000;
                                    fj.breakTorque = 1000000;
                                }
                            }
                        }
                    }
                    lastobj = obj;

                    numberOfBlocksDrawn++;
                    if (DrawCasing)
                    {
                        if (lastCubeDrawn)
                            lastCubeDrawn.GetComponent<MeshRenderer>().material = m_Material_Blank;
                        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        cube.transform.position = objParent.transform.position + new Vector3(x, height + bh2 + totalHeightUpToCurrentCourse, z + scaleChange.z / 2 + bht2);
                        cube.transform.localScale = new Vector3(0.1f, bhtl, blockwide);
                        cube.transform.rotation = Quaternion.Euler(0, 90, 360 - (90 - PyramidInclination));
                        cube.isStatic = true;
                        cube.GetComponent<MeshRenderer>().material = m_Material_Blank;
                        cube.AddComponent<Rigidbody>();
                        cube.GetComponent<Rigidbody>().isKinematic = true;
                        cube.GetComponent<Rigidbody>().useGravity = false;
                        cube.tag = "Block";
                        /*if (objParent)
                            cube.transform.parent = objParent.transform;*/
                        cube.transform.parent = row_gameObject.transform;
                        // internal ramp not to draw blocks in the last terrace
                        if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                            cube.SetActive(false);
                        cube.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                    }
                    //numberOfBlocks++;                    
                    //bxi++;
                    //biter++;
                    num_block_real++;
                    blocksfraction = blocksfraction + scaleChange.z / blockwide;
                    var blockscale = scaleChange.z / blockwide;
                    v0 = new Vector3(x, totalHeightUpToCurrentCourse, z);
                    var dist_horiz = GetHorizontalDistance(v0);                              // distance horizontal
                    if (rampMethod == RampMethodType.Straight || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                    {
                        distblocksrow += distramprow + dist_horiz;
                        distblocksramprow += distramprow;
                    }
                    else
                    if (rampMethod == RampMethodType.Spiral ||
                        rampMethod == RampMethodType.Internal ||
                        rampMethod == RampMethodType.Feasible ||
                        rampMethod == RampMethodType.Spurred ||
                        rampMethod == RampMethodType.Lehner)
                    {
                        distblocksrow += old_length_spiral + distramprow + dist_horiz;
                        distblocksramprow += old_length_spiral + distramprow;
                    }
                    else
                    {
                        distblocksrow += old_length + distramprow + dist_horiz;
                        distblocksramprow += old_length + distramprow;
                    }                    
                    forceblocksrow_horiz += dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksrow_vert += forceramprow * blockscale;
                    forceblocksrow_horiz_total += dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksrow_vert_total += forceramprow * blockscale;
                    forceblocksrow_total += forceramprow * blockscale + dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksrow += forceramprow * blockscale + dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksramprow += forceramprow * blockscale;
                    forceblocksrow_total_total += forceramprow * blockscale + dist_horiz * frictionCoef * massBlock * g * blockscale;
                    if (maxBlocks > 0 && numberOfBlocks > maxBlocks) break;
                }
                x += blockwide;
                if (maxBlocks > 0 && numberOfBlocks > maxBlocks) break;
            }
            // last block X
            if ((!DrawOnlyRow || row == DrawRow) && (x != bs2 - sepi) && (!halfPyramid || x < 0))
            {
                // adapt block size
                scaleChange = new Vector3(blockwide - blockSeparation, currentCourseHeight, blockwide - blockSeparation);
                scaleChange.x = bs2 - sepi - (x - bw2);
                x = x - (blockwide - scaleChange.x) / 2;
                z = -bs2 + sepi + bw2;
                numberOfBlocksZ = 0;
                lastobj = null;
                while (z < bs2 - sepi - bw2)
                {
                    numberOfBlocksZ++;
                    if ((x < -bs2 + sepi + blockwide) || (x > bs2 - sepi - blockwide) || (z < -bs2 + sepi + blockwide) || (z > bs2 - sepi - blockwide) || (DrawUntilRow && row == DrawRow && !isRigidBody))
                    {
                        /*if (i == 0)
                            obj = Instantiate(RockDivPrefab, new Vector3(x, height + bh2 + i * blockheight, z), Quaternion.identity);
                        else*/
                        // Avoid creating temporary blocks that will be merged immediately.
                        int fractionalPrefabX = UnityEngine.Random.Range(0, RockPrefab.Length);
                        GameObject objant = createdObjectsArray[numberOfBlocksZ];
                        float totalMass = 0;
                        obj = null;

                        if (!objant || isRigidBody || !isStatic || !useGPUInstancing)
                        {
                            obj = Instantiate(RockPrefab[fractionalPrefabX],
                                objParent.transform.position + new Vector3(x, height + bh2 + totalHeightUpToCurrentCourse, z),
                                Quaternion.identity);

                            obj.transform.name = "Block_" + row + "_" + numberOfBlocksX + "_" + numberOfBlocksZ;
                            obj.transform.parent = row_gameObject.transform;
                            obj.transform.localScale = scaleChange;

                            if (isRigidBody)
                            {
                                Rigidbody rb = obj.GetComponent<Rigidbody>();
                                if (rb)
                                {
                                    rb.mass = massBlock * scaleChange.x / blockwide;
                                    totalMass = rb.mass;
                                }
                            }

                            // Hide blocks on the last terrace of the internal ramp.
                            if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                                obj.SetActive(false);

                            obj.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                        }
                        if (objant)
                        {
                            GameObject objnew = Instantiate(RockPrefab[UnityEngine.Random.Range(0, RockPrefab.Length)],
                                    new Vector3(objant.transform.position.x + scaleChange.x / 2,
                                                objant.transform.position.y,
                                                objant.transform.position.z), 
                                    Quaternion.identity);
                            objnew.transform.name = "BlockComb_X_" + row + "_" + numberOfBlocksX + "_" + numberOfBlocksZ;
                            objnew.transform.localScale = new Vector3(objant.transform.localScale.x + scaleChange.x, objant.transform.localScale.y, objant.transform.localScale.z);
                            /*if (objParent)
                                objnew.transform.parent = objParent.transform;*/
                            objnew.transform.parent = row_gameObject.transform;
                            // internal ramp not to draw blocks in the last terrace
                            if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                                objnew.SetActive(false);
                            if (DrawCasing)
                                objnew.GetComponent<MeshRenderer>().material = m_Material_Blank;
                            objnew.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;

                            if (isRigidBody)
                            {
                                Rigidbody rb1 = objant.GetComponent<Rigidbody>();
                                if (rb1)
                                    totalMass += rb1.mass;
                            }

                            // delete previous objects
                            if (objant) Destroy(objant);
                            if (obj) Destroy(obj);
                            /*Rigidbody rb = obj.GetComponent<Rigidbody>();
                            obj.transform.name = obj.transform.name+"_merged1";
                            obj.isStatic = true;
                            rb.isKinematic = true;
                            rb.useGravity = false;
                            rb = objant.GetComponent<Rigidbody>();
                            objant.transform.name = objant.transform.name + "_merged2";
                            objant.isStatic = true;
                            rb.isKinematic = true;
                            rb.useGravity = false;*/

                            lastobj = null;                            
                            obj = objnew;
                        }                        
                        obj.isStatic = isStatic || row == 0;
                        if (isRigidBody)
                        {
                            Rigidbody rb = obj.GetComponent<Rigidbody>();
                            if (rb)
                            {
                                rb.mass = totalMass;
                                //rb.isKinematic = false;
                                //rb.useGravity = true;
                            }
                            // fixed Joints
                            objant = GameObject.Find("BlockComb_X_" + row + "_" + numberOfBlocksX + "_" + (numberOfBlocksZ-1));
                            if (useFixedJoints && objant && row > 0)
                            {
                                FixedJoint fj = obj.AddComponent<FixedJoint>();
                                fj.connectedBody = objant.GetComponent<Rigidbody>();
                                fj.breakForce = 1000000;
                                fj.breakTorque = 1000000;
                            }
                            objant = GameObject.Find("Block_" + row + "_" + (numberOfBlocksX - 1) + "_" + numberOfBlocksZ);
                            if (useFixedJoints && objant && row > 0)
                            {
                                FixedJoint fj = obj.AddComponent<FixedJoint>();
                                fj.connectedBody = objant.GetComponent<Rigidbody>();
                                fj.breakForce = 1000000;
                                fj.breakTorque = 1000000;
                            }
                            // Raycast to detect GameObjects in that direction
                            if (row > 0)
                            {
                                RaycastHit hit;
                                if (Physics.Raycast(obj.transform.position, Vector3.down, out hit, currentCourseHeight, blockLayer))
                                {
                                    Rigidbody otherRb = hit.collider.GetComponent<Rigidbody>();
                                    if (otherRb != null)
                                    {
                                        // Connect the new object with the hit object
                                        FixedJoint fj = obj.AddComponent<FixedJoint>();
                                        fj.connectedBody = otherRb;
                                        fj.breakForce = 1000000;
                                        fj.breakTorque = 1000000;
                                    }
                                }
                            }
                        }
                        lastobj = obj;

                        numberOfBlocksDrawn++;
                        if (DrawCasing)
                        {
                            if (lastCubeDrawn)
                                lastCubeDrawn.GetComponent<MeshRenderer>().material = m_Material_Blank;
                            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            cube.transform.position = objParent.transform.position + new Vector3(x + scaleChange.x / 2 + bht2, height + bh2 + totalHeightUpToCurrentCourse, z);
                            cube.transform.localScale = new Vector3(0.1f, bhtl, blockwide);
                            cube.transform.rotation = Quaternion.Euler(0, 0, (90 - PyramidInclination));
                            cube.isStatic = true;
                            cube.GetComponent<MeshRenderer>().material = m_Material_Blank;
                            cube.AddComponent<Rigidbody>();
                            cube.GetComponent<Rigidbody>().isKinematic = true;
                            cube.GetComponent<Rigidbody>().useGravity = false;
                            cube.tag = "Block";
                            /*if (objParent)
                                cube.transform.parent = objParent.transform;*/
                            cube.transform.parent = row_gameObject.transform;
                            // internal ramp not to draw blocks in the last terrace
                            if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                                cube.SetActive(false);
                            cube.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                        }
                    }
                    //numberOfBlocks++;
                    //bxi++;
                    //biter++;
                    num_block_real++;
                    // Exclude fractional X blocks inside the Arnold channel.
                    if (arnoldChannel &&
                        Mathf.Abs(z) < (arnoldWidth + blockwide) * 0.5f &&
                        bs2 - sepi > arnoldCutX)
                    {
                        z += blockwide;
                        continue;
                    }
                    blocksfraction = blocksfraction + scaleChange.x / blockwide;
                    var blockscale = scaleChange.x / blockwide;
                    v0 = new Vector3(x, totalHeightUpToCurrentCourse, z);
                    var dist_horiz = GetHorizontalDistance(v0); // Horizontal distance to the current block.
                    z += blockwide;                            // distance horizontal
                    if (rampMethod == RampMethodType.Straight || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                    {
                        distblocksrow += distramprow + dist_horiz;
                        distblocksramprow += distramprow;
                    }
                    else
                    if (rampMethod == RampMethodType.Spiral ||
                        rampMethod == RampMethodType.Internal ||
                        rampMethod == RampMethodType.Feasible ||
                        rampMethod == RampMethodType.Spurred ||
                        rampMethod == RampMethodType.Lehner)
                    {
                        distblocksrow += old_length_spiral + distramprow + dist_horiz;
                        distblocksramprow += old_length_spiral + distramprow;
                    }
                    else
                    {

                        distblocksrow += old_length + distramprow + dist_horiz;
                        distblocksramprow += old_length + distramprow;
                    }
                    forceblocksrow_horiz += dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksrow_vert += forceramprow * blockscale;
                    forceblocksrow_horiz_total += dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksrow_vert_total += forceramprow * blockscale;
                    forceblocksrow_total += forceramprow * blockscale + dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksrow += forceramprow * blockscale + dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksramprow += forceramprow * blockscale;
                    forceblocksrow_total_total += forceramprow * blockscale + dist_horiz * frictionCoef * massBlock * g * blockscale;
                    if (maxBlocks > 0 && numberOfBlocks > maxBlocks) break;
                }
                // last block Z
                if (z != bs2 - sepi)
                {
                    // adapt block size
                    scaleChange.z = bs2 - sepi - (z - bw2);
                    z = z - (blockwide - scaleChange.z) / 2;
                    // Avoid creating temporary corner blocks that will be merged immediately.
                    int fractionalPrefabXZ = UnityEngine.Random.Range(0, RockPrefab.Length);
                    float totalMass = 0;
                    obj = null;

                    if (!lastobj || isRigidBody || !isStatic || !useGPUInstancing)
                    {
                        obj = Instantiate(RockPrefab[fractionalPrefabXZ],
                            objParent.transform.position + new Vector3(x, height + bh2 + totalHeightUpToCurrentCourse, z),
                            Quaternion.identity);

                        obj.transform.parent = row_gameObject.transform;
                        obj.transform.localScale = scaleChange;

                        if (isRigidBody)
                        {
                            Rigidbody rb = obj.GetComponent<Rigidbody>();
                            if (rb)
                            {
                                rb.mass = massBlock * (scaleChange.x * scaleChange.z) / (blockwide * blockwide);
                                totalMass = rb.mass;
                            }
                        }

                        // Hide blocks on the last terrace of the internal ramp.
                        if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                            obj.SetActive(false);

                        obj.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                    }

                    if (lastobj)
                    {
                        GameObject objnew = Instantiate(RockPrefab[UnityEngine.Random.Range(0, RockPrefab.Length)],
                                    new Vector3(lastobj.transform.position.x,
                                                lastobj.transform.position.y,
                                                lastobj.transform.position.z + scaleChange.z / 2),
                                    Quaternion.identity);
                        objnew.transform.name = "BlockComb_XZ_" + row + "_" + numberOfBlocksX + "_" + numberOfBlocksZ;
                        objnew.transform.localScale = new Vector3(lastobj.transform.localScale.x, lastobj.transform.localScale.y, lastobj.transform.localScale.z + scaleChange.z);
                        /*if (objParent)
                            objnew.transform.parent = objParent.transform;*/
                        objnew.transform.parent = row_gameObject.transform;
                        // internal ramp not to draw blocks in the last terrace
                        if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                            objnew.SetActive(false);
                        if (DrawCasing)
                            objnew.GetComponent<MeshRenderer>().material = m_Material_Blank;
                        objnew.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;

                        if (isRigidBody)
                        {
                            Rigidbody rb1 = lastobj.GetComponent<Rigidbody>();
                            if (rb1)
                                totalMass += rb1.mass;
                        }

                        // delete previous objects
                        FixedJoint fj = lastobj.GetComponent<FixedJoint>();
                        if (lastobj)
                            Destroy(lastobj);
                        if (obj)
                            Destroy(obj);
                        /*Rigidbody rb = obj.GetComponent<Rigidbody>();
                        obj.transform.name = obj.transform.name + "_merged1";
                        obj.isStatic = true;
                        rb.isKinematic = true;
                        rb.useGravity = false;
                        rb = lastobj.GetComponent<Rigidbody>();
                        lastobj.transform.name = lastobj.transform.name + "_merged2";
                        lastobj.isStatic = true;
                        rb.isKinematic = true;
                        rb.useGravity = false;*/

                        // Remove the matching active Z block replaced by the combined XZ corner.
                        if (lastCombinedZ.x == numberOfBlocksX &&
                            lastCombinedZ.z == numberOfBlocksZ &&
                            lastCombinedZ.block &&
                            lastCombinedZ.block.activeInHierarchy)
                            Destroy(lastCombinedZ.block);

                        lastobj = null;
                        if (fj)
                        {
                            lastobj = fj.connectedBody.gameObject;
                        }
                        obj = objnew;
                    }
                    obj.isStatic = isStatic || row == 0;
                    if (isRigidBody)
                    {
                        Rigidbody rb = obj.GetComponent<Rigidbody>();
                        if (rb)
                        {
                            rb.mass = massBlock * (obj.transform.localScale.x * obj.transform.localScale.z) / (blockwide * blockwide);
                            //rb.isKinematic = false;
                            //rb.useGravity = true;
                        }
                        // fixed Joints
                        if (useFixedJoints && lastobj && row > 0)
                        {
                            FixedJoint fj = obj.AddComponent<FixedJoint>();
                            fj.connectedBody = lastobj.GetComponent<Rigidbody>();
                            fj.breakForce = 1000000;
                            fj.breakTorque = 1000000;
                        }
                        GameObject objant = GameObject.Find("BlockComb_Z_" + row + "_" + (numberOfBlocksX - 1) + "_" + numberOfBlocksZ);
                        if (useFixedJoints && objant && row > 0)
                        {
                            FixedJoint fj = obj.AddComponent<FixedJoint>();
                            fj.connectedBody = objant.GetComponent<Rigidbody>();
                            fj.breakForce = 1000000;
                            fj.breakTorque = 1000000;
                        }
                        // Raycast to detect GameObjects in that direction
                        if (row > 0)
                        {
                            RaycastHit hit;
                            if (Physics.Raycast(obj.transform.position, Vector3.down, out hit, currentCourseHeight, blockLayer))
                            {
                                Rigidbody otherRb = hit.collider.GetComponent<Rigidbody>();
                                if (otherRb != null)
                                {
                                    // Connect the new object with the hit object
                                    FixedJoint fj = obj.AddComponent<FixedJoint>();
                                    fj.connectedBody = otherRb;
                                    fj.breakForce = 1000000;
                                    fj.breakTorque = 1000000;
                                }
                            }
                        }
                    }
                    numberOfBlocksDrawn++;
                    if (DrawCasing)
                    {
                        if (lastCubeDrawn)
                            lastCubeDrawn.GetComponent<MeshRenderer>().material = m_Material_Blank;
                        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        cube.transform.position = objParent.transform.position + new Vector3(x + scaleChange.x / 2 + bht2, height + bh2 + totalHeightUpToCurrentCourse, z);
                        cube.transform.localScale = new Vector3(0.1f, bhtl, blockwide);
                        cube.transform.rotation = Quaternion.Euler(0, 0, (90 - PyramidInclination));
                        cube.isStatic = true;
                        cube.GetComponent<MeshRenderer>().material = m_Material_Blank;
                        cube.AddComponent<Rigidbody>();
                        cube.GetComponent<Rigidbody>().isKinematic = true;
                        cube.GetComponent<Rigidbody>().useGravity = false;
                        cube.tag = "Block";
                        /*if (objParent)
                            cube.transform.parent = objParent.transform;*/
                        cube.transform.parent = row_gameObject.transform;
                        // internal ramp not to draw blocks in the last terrace
                        if (rampMethod == RampMethodType.Internal && DrawUntilRow && row == DrawRow)
                            cube.SetActive(false);
                        cube.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                    }                

                    //numberOfBlocks++;                    
                    //bxi++;
                    //biter++;
                    num_block_real++;
                    var blockscale = (scaleChange.x * scaleChange.z) / (blockwide * blockwide);
                    blocksfraction += blockscale;
                    v0 = new Vector3(x, totalHeightUpToCurrentCourse, z);
                    var dist_horiz = GetHorizontalDistance(v0);
                    if (rampMethod == RampMethodType.Straight || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                    {
                        distblocksrow += distramprow + dist_horiz;
                        distblocksramprow += distramprow;
                    }
                    else
                    if (rampMethod == RampMethodType.Spiral ||
                        rampMethod == RampMethodType.Internal ||
                        rampMethod == RampMethodType.Feasible ||
                        rampMethod == RampMethodType.Spurred ||
                        rampMethod == RampMethodType.Lehner)
                    {
                        distblocksrow += old_length_spiral + distramprow + dist_horiz;
                        distblocksramprow += old_length_spiral + distramprow;
                    }
                    else
                    {
                        distblocksrow += old_length + distramprow + dist_horiz;
                        distblocksramprow += old_length + distramprow;
                    }
                    forceblocksrow_horiz += dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksrow_vert += forceramprow * blockscale;
                    forceblocksrow_horiz_total += dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksrow_vert_total += forceramprow * blockscale;
                    forceblocksrow_total += forceramprow * blockscale + dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksrow += forceramprow * blockscale + dist_horiz * frictionCoef * massBlock * g * blockscale;
                    forceblocksramprow += forceramprow * blockscale;
                    forceblocksrow_total_total += forceramprow * blockscale + dist_horiz * frictionCoef * massBlock * g * blockscale;
                    if (maxBlocks > 0 && numberOfBlocks > maxBlocks) break;
                }
                x += blockwide;
                if (maxBlocks > 0 && numberOfBlocks > maxBlocks) break;
            }
            // Accumulate the net stone volume before rounding fractional blocks.
            if (arnoldChannel)
            {
                ArnoldNetStoneVolume += ((double)bxi + blocksfraction)
                    * blockwide * blockwide * currentCourseHeight;
            }

            // Preserve the unrounded equivalent block count for Feasible logistics.
            float feasibleEquivalentBlocks = bxi + blocksfraction;

            // EMB10A: Record gross stone volume before fractional rounding.
            if (exportIEREmbankment &&
                rampMethod == RampMethodType.Integrated &&
                optionRamp == 1 &&
                Method4Ramp && !Method2Ramp &&
                !Method8Ramp && !Method16Ramp &&
                !useKhufuCourseHeights && !useKhafreCourseHeights &&
                !DrawOnlyRow && !halfPyramid && maxBlocks <= 0)
            {
                double stoneVolume = ((double)bxi + blocksfraction)
                    * blockwide * blockwide * currentCourseHeight;

                // Count physical ramps, including the descending ramp.
                int physicalRamps = ierLiftOrigin.HasValue ? 0
                    : base_size > minBaseSize4Ramps ? 4
                    : base_size > minBaseSize2Ramps ? 2 : 1;

                // Match the width used by the ramp drawing methods.
                double rampWidth = physicalRamps > 0
                    ? (height > heightChangeRampConf
                        ? holeWide2 : holeWide) * (double)blockwide
                    : 0.0;

                // Horizontal projection of one inclined course.
                double dx = (double)plannedSetback / plannedCourses;
                double dz = ((double)base_size - plannedSetback)
                    / plannedCourses;

                double horizontalRun = physicalRamps > 0
                    ? Math.Sqrt(dx * dx + dz * dz)
                    : 0.0;

                ierEmbankmentRows.Add((
                    row,
                    (double)row * currentCourseHeight,
                    currentCourseHeight,
                    stoneVolume,
                    physicalRamps,
                    rampWidth,
                    horizontalRun));
            }

            bxi += Mathf.CeilToInt(blocksfraction);
            biter += Mathf.CeilToInt(blocksfraction);
            numberOfBlocks += Mathf.CeilToInt(blocksfraction);
            createdObjectsArray = null;

            // Exclude lower-course transport without changing pyramid geometry.
            bool skipInternalTransport =
                rampMethod == RampMethodType.Internal &&
                excludeLowerInternalTransport &&
                totalHeightUpToCurrentCourseTotal <= internalRampStraightRampHigh;

            if (skipInternalTransport)
            {
                // Exclude transported blocks from course and iteration statistics.
                biter -= bxi;
                bxi = 0;

                // Reset transport distances for this course.
                distblocksrow = 0.0;
                distblocksramprow = 0.0;

                // Reset mechanical work for this course.
                forceblocksrow = 0.0;
                forceblocksramprow = 0.0;
                forceblocksrow_vert = 0.0;
                forceblocksrow_horiz = 0.0;
                forceblocksrow_total = 0.0;

                // No internal transport has occurred below the transition.
                forceblocksrow_vert_total = 0.0;
                forceblocksrow_horiz_total = 0.0;
                forceblocksrow_total_total = 0.0;
            }

            if (maxBlocks > 0 && numberOfBlocks > maxBlocks) break;
            // row values      
            if (showInfoRow || showInfoLevel)
            {
                if (showInfoRow)
                {
                    int num_ramps_headways = 1;
                    if (PyramidHeadwayType == PyramidHeadwayType.Double_Ramp)
                        num_ramps_headways = 2;
                    if (PyramidHeadwayType == PyramidHeadwayType.Four_Ramp)
                        num_ramps_headways = 3;
                    if (PyramidHeadwayType == PyramidHeadwayType.Adaptative)
                    {
                        if (level == 0)
                        {
                            if (row < 10 && Method16Ramp)
                                num_ramps_headways = 12;
                            else
                            if (row < 21 && Method8Ramp)
                                num_ramps_headways = 6;
                            else
                                num_ramps_headways = 3;
                        }
                        else
                        {
                            if (row < 184 && Method4Ramp)
                                num_ramps_headways = 3;
                            else
                            if (row < 199 && Method4Ramp)
                                num_ramps_headways = 2;
                            else
                                num_ramps_headways = 1;                            
                        }
                    }
                    if (!Method4Ramp && !Method2Ramp)
                        num_ramps_headways = 1;

                    // Match IER hauling capacity to the actual ramp configuration.
                    if (rampMethod == RampMethodType.Integrated &&
                        optionRamp == 1 &&
                        Method4Ramp && !Method2Ramp &&
                        !Method8Ramp && !Method16Ramp &&
                        PyramidHeadwayType == PyramidHeadwayType.Four_Ramp)
                    {
                        if (useThreeIEREntrances)
                            num_ramps_headways = 3;
                        else if (base_size > minBaseSize2Ramps)
                            num_ramps_headways = 2;
                        else
                            num_ramps_headways = 1;
                    }

                    // Match the hauling capacity to the active spiral entrances.
                    if (useExternalSpiral && Method4Ramp && !Method2Ramp &&
                        PyramidHeadwayType == PyramidHeadwayType.Four_Ramp)
                    {
                        // Dunham's four-ramp system uses three ascending ramps.
                        num_ramps_headways = useDunhamTraffic ? 3 : spiralEntrances;
                    }

                    // CALCULATE PROGRESS RATIO DEPENDING ON RAMP TYPE
                    float progress_ratio = 0f;

                    if (rampMethod == RampMethodType.Straight || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                    {
                        // Normalize hybrid routes by the elevation reached at the course base.
                        progress_ratio = feasibleTransport || lehnerTransport
                                                    ? Mathf.Clamp01(totalHeightUpToCurrentCourseTotal / Height)
                            : distramprow / ramp_total_length;
                    }
                    else if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Internal || rampMethod == RampMethodType.Lehner)
                    {
                        progress_ratio = (old_length_spiral + distramprow) / ramp_total_length;
                    }
                    else
                    {
                        // Integrated Ramp (Exponential volume curve)
                        // Avoid adding an extra course due to floating-point rounding.
                        int total_rows = Mathf.CeilToInt(Height / blockheight - 0.0001f);
                        float vertical_progress = Mathf.Clamp01((float)row / total_rows);

                        float curve_power = MaxHeadway / 10.0f;
                        progress_ratio = Mathf.Pow(vertical_progress, curve_power);
                    }

                    // DYNAMIC HEADWAY ADJUSTMENT: PERCENTAGE INCREMENT BASED ON TEAM SIZE
                    float baseAngleRad = 7f * Mathf.Deg2Rad;
                    float baseFriction = 0.20f;
                    int baseMen = 24;

                    float baseRequiredForce = massBlock * g * (Mathf.Sin(baseAngleRad) + baseFriction * Mathf.Cos(baseAngleRad));
                    float pullForcePerMan = baseRequiredForce / baseMen;

                    // Report the calibrated pulling force used by the headway model.
                    if (row == 0)
                    {
                        string headwayInfo = $"Headway - Force per puller (N): {pullForcePerMan:F2}";
                        Debug.Log(headwayInfo);
                        writer.WriteLine(headwayInfo);
                    }

                    // Determine effective hauling mass based on Stephen's limits if enabled
                    float effectiveHaulingMass = haulingMassPerTrip;

                    if (useStephenMassLimits)
                    {
                        // Get the absolute height from the base directly using the existing function
                        float absoluteHeightFromGround = GetHeightAtCourse(row_ori + i);
                        if (rampMethod == RampMethodType.Spurred)
                        {
                            // Avoid division by zero or negative values with Mathf.Max
                            float heightForMass = Mathf.Max(absoluteHeightFromGround, 1.0f);

                            // Directly apply Stephen's equation: M_max(h) = 108 000 * h^(-0.788) kg
                            effectiveHaulingMass = stephenCoefficient * Mathf.Pow(heightForMass, stephenExponent);

                            // Treat Stephen's equation as an upper load limit.
                            if (limitSpurredHaulingMass && haulingMassPerTrip > 0f)
                                effectiveHaulingMass = Mathf.Min(
                                    effectiveHaulingMass, haulingMassPerTrip);
                        }
                        else if (rampMethod == RampMethodType.Feasible)
                        {
                            // Directly assign the specific mass value according to the construction phase/height
                            if (UsesStraightTransport(absoluteHeightFromGround))
                            {
                                // Feasible – initial straight limestone ramp limit
                                effectiveHaulingMass = feasibleInitialStraightRampMaxMass;
                            }
                            else if (absoluteHeightFromGround > (Height * 0.8f))
                            {
                                // Feasible – upper platform limit
                                effectiveHaulingMass = feasiblePlatformMaxMass;
                            }
                            else
                            {
                                // Feasible – secondary spiral ramp limit
                                effectiveHaulingMass = feasibleSecondarySpiralMaxMass;
                            }
                        }

                        // Determine active working lanes (lines of traffic) based on Stephen's Feasible model
                        int activeWorkingLanes = stephenLanesAboveTransition;
                        if (absoluteHeightFromGround <= stephenFeasibleTransitionHeight)
                        {
                            activeWorkingLanes = stephenLanesBelowTransition; 
                        }
                        else
                        {
                            activeWorkingLanes = stephenLanesAboveTransition; 
                        }

                        // Ensure the distribution accounts for the active lanes
                        num_ramps_headways = activeWorkingLanes;
                    }

                    // Calculate required force using the effective hauling mass for logistics
                    // Use the nominal ramp inclination as the baseline for team sizing.
                    // Match team sizing to the active Feasible ramp.
                    float teamAngle = feasibleTransport
                        ? (UsesStraightTransport(totalHeightUpToCurrentCourseTotal)
                            ? rampInclinationRad
                            : feasibleSpiralAngle)
                        : RampInclination * Mathf.Deg2Rad;

                    // Size the hauling team for the steepest ramp on the route.
                    if (spurredTransport)
                    {
                        teamAngle = UsesStraightTransport(totalHeightUpToCurrentCourseTotal)
                            ? rampInclinationRad
                            : Mathf.Max(rampInclinationRad, feasibleSpiralAngle);
                    }

                    // Optionally reinforce hauling teams on the upper ramp segments.
                    // LH7: Size the team for the steepest effective uphill segment.
                    if (lehnerTransport)
                    {
                        // At a turn, the load has only completed the preceding segments.
                        teamAngle = real_level > 0 && i == 0
                            ? previousMaxAngle
                            : Mathf.Max(previousMaxAngle, spiralAngle);
                    }
                    else if (useUpperRampTeamAdjustment)
                    {
                        float partialAngle = distramprow > 0f ? incliramprow : 0f;

                        // Keep the nominal team size as a minimum.
                        teamAngle = Mathf.Max(teamAngle, Mathf.Max(previousMaxAngle, partialAngle));
                    }

                    float currentRequiredForce = effectiveHaulingMass * g *
                        (Mathf.Sin(teamAngle) + frictionCoef * Mathf.Cos(teamAngle));

                    int totalMen = Mathf.CeilToInt(currentRequiredForce / pullForcePerMan);

                    // Apply Stephen's team formation only to Spurred.
                    int workersPerRow = rampMethod == RampMethodType.Spurred
                        ? (totalMen > 100 ? 8 : 4)
                        : 2;

                    int rowsOfMen = Mathf.CeilToInt((float)totalMen / workersPerRow);
                    // Apply Stephen's row spacing only to Spurred.
                    float distanceBetweenRows = rampMethod == RampMethodType.Spurred
                        ? spurredRowSpacing
                        : 1.5f;

                    // The reference team contains 24 workers.
                    float baseWorkersPerRow = rampMethod == RampMethodType.Spurred
                        ? 4f : 2f;

                    float baseSpatialFootprint =
                        Mathf.Ceil(baseMen / baseWorkersPerRow) * distanceBetweenRows
                        + sledgeLength + dynamicBuffer;
                    float currentSpatialFootprint = (rowsOfMen * distanceBetweenRows) + sledgeLength + dynamicBuffer;

                    float incrementPercentage = (currentSpatialFootprint - baseSpatialFootprint) / baseSpatialFootprint;

                    float physics_min_headway = MinHeadway * (1f + incrementPercentage);

                    // Calculate team dimensions
                    // Use the minimum whole number of workers required to provide sufficient traction.
                    int currentWorkers = totalMen;
                    // Reuse the previously calculated team formation.
                    int currentRows = rowsOfMen;
                    // Preserve the original team length calculation for other methods.
                    float currentTeamLength = rampMethod == RampMethodType.Spurred
                        ? currentRows * distanceBetweenRows
                        : (currentRows * distanceBetweenRows) - 1.0f;

                    // Effective buffer calculated directly using dynamicBuffer as the baseline minimum floor
                    float effectiveBuffer = Mathf.Max(
                            dynamicBuffer,
                            bufferMin + teamBufferFactor * currentTeamLength
                        );

                    // Total safety distance incorporating the appropriate buffer
                    float physics_safety_dist = currentTeamLength + sledgeLength + effectiveBuffer;

                    float physics_headway_min = (physics_safety_dist / pullingSpeedRampMetersPerSecond) / 60.0f;

                    // Compute landing occupancy for every course served through a turn.
                    float zigClearSeconds = 0f;
                    float zigOccupiedSeconds = 0f;

                    if (zigTurns && real_level > 0)
                    {
                        // Include the complete hauling formation and loaded sledge.
                        float trainLength = currentTeamLength
                            + Mathf.Max(sledgeLength, blockwide);

                        // Apply the reduced speed throughout the landing manoeuvre.
                        float turnSpeed = pullingSpeedRampMetersPerSecond
                            * Mathf.Clamp(zigTurnSpeedFactor, 0.1f, 1f);

                        zigClearSeconds = (trainLength + zigTurnPath)
                            / Mathf.Max(0.001f, turnSpeed);

                        // Add stationary reorganisation time only once.
                        zigOccupiedSeconds = zigClearSeconds
                            + Mathf.Max(0f, zigRegroupSeconds);
                    }

                    // Check the first course of each ZigZag return run.
                    if (zigTurns && !zigLift && i == 0 && real_level > 0)
                    {
                        // Calculate the swept envelope of the loaded sledge.
                        float radius = ZigLaneSpacing * 0.5f;

                        float halfLoad = Mathf.Max(
                            zigSledgeWidth, blockwide) * 0.5f;

                        float halfLen = Mathf.Max(
                            sledgeLength, blockwide) * 0.5f;

                        float sweep = Mathf.Sqrt(
                            (radius + halfLoad) * (radius + halfLoad)
                            + halfLen * halfLen);

                        // Reconstruct the actual landing dimensions.
                        float lane = Mathf.Max(holeWide, holeWide2) * blockwide;
                        float offset = Mathf.Max(0f, zigZagOffsetMetres);

                        float step = GetBlockHeightForRow(row_ori - 1)
                                     / pyramid_inclination_tg;

                        float outer = Mathf.Max(
                            offset + ZigLaneSpacing + lane * 0.5f,
                            step + lane);

                        float span = outer + Mathf.Min(
                            zigZagLandingSize, base_size * 0.5f);

                        float centre = offset + radius;

                        // Calculate the minimum theoretical clearances.
                        float sideGap = Mathf.Min(
                            centre - step, outer - centre) - sweep;

                        float endGap = span - halfLen - sweep;

                        float laneGap = Mathf.Min(holeWide, holeWide2)
                                        * blockwide * 0.5f - halfLoad;

                        // Estimate the occupied length of the hauling formation.
                        float train = currentTeamLength + 2f * halfLen;

                        // Include straight entry and exit before and after turning.
                        float path = zigTurnPath;

                        Debug.Log(
                            $"ZZ6C.3 turn={real_level} height={height:F2} m " +
                            $"sideGap={sideGap:F3} endGap={endGap:F3} " +
                            $"laneGap={laneGap:F3} m " +
                            $"innerRadius={radius - halfLoad:F3} m " +
                            $"team={totalMen} rows={rowsOfMen} " +
                            $"train={train:F2} deckDepth={span:F3} m " +
                            $"turnPath={path:F3} m " +
                            $"clear={zigClearSeconds:F1} s occupied={zigOccupiedSeconds:F1} s " +
                            $"enabled={useZigTurnHeadway} " +
                            $"spacing={physics_headway_min * 60f:F1} s");
                    }

                    float current_headway = physics_min_headway + progress_ratio * (MaxHeadway - physics_min_headway);

                    current_headway = Mathf.Min(current_headway, MaxHeadway);

                    // Enforce the minimum headway required by team spacing and ramp speed.
                    current_headway = Mathf.Max(current_headway, physics_headway_min);

                    float dynamic_average_headway = (physics_headway_min > AverageHeadway)
                        ? physics_headway_min
                        : AverageHeadway;

                    // Independent landings can operate simultaneously.
                    if (useZigTurnHeadway && zigTurns && real_level > 0)
                    {
                        float turnMinutes = zigOccupiedSeconds / 60f;

                        // Apply only the additional delay imposed by landing capacity.
                        dynamic_average_headway = Mathf.Max(
                            dynamic_average_headway, turnMinutes);

                        current_headway = Mathf.Max(
                            current_headway, turnMinutes);
                    }

                    float bxi_ramp = Mathf.Round(bxi / num_ramps_headways);

                    // Use effectiveHaulingMass instead of haulingMassPerTrip for the correct mass ratio/trip factor
                    float massRatio = massBlock / effectiveHaulingMass;
                    // Avoid rounding fractional stone mass before calculating trips.
                    // Use unrounded equivalent block mass before calculating trips.
                    float effectiveTrips = (rampMethod == RampMethodType.Feasible ||
                        rampMethod == RampMethodType.Spurred
                        ? feasibleEquivalentBlocks
                        : bxi) * massRatio;

                    // Optionally restrict Feasible loads to whole standard blocks.
                    // Retain mass-equivalent transport when smaller stones are required.
                    if (rampMethod == RampMethodType.Feasible &&
                        useStephenMassLimits &&
                        useFeasibleWholeBlockTrips &&
                        effectiveHaulingMass >= massBlock)
                    {
                        int blocksPerTrip = Mathf.FloorToInt(
                            effectiveHaulingMass / massBlock);

                        effectiveTrips = Mathf.Ceil((float)bxi / blocksPerTrip);
                    }

                    // Distribute the effective trips among the active ramp(s).
                    // Include the final incomplete batch of simultaneous hauling trips.
                    // Count partially loaded trips as complete trips.
                    float effectiveTrips_ramp =
                        (rampMethod == RampMethodType.Integrated ||
                         rampMethod == RampMethodType.Feasible ||
                         rampMethod == RampMethodType.Spurred ||
                         (useExternalSpiral && Method4Ramp && !Method2Ramp))
                        ? Mathf.Ceil(effectiveTrips / num_ramps_headways)
                        : Mathf.Round(effectiveTrips / num_ramps_headways);

                    // Balance consecutive steps across independent lifting crews.
                    if (auxiliaryLift && useZigLiftHeadway && i > 0 &&
                        effectiveTrips_ramp > 0f)
                    {
                        int stepsPerCrew = Mathf.CeilToInt(
                            (float)i / Mathf.Max(1, zigLiftCrews));

                        // Convert the busiest stage time to minutes per ramp trip.
                        float liftMinutes = stepsPerCrew
                            * Mathf.Max(0f, zigLiftSecondsPerStep) / 60f
                            * bxi / effectiveTrips_ramp;

                        // Hauling and lifting operate concurrently.
                        dynamic_average_headway = Mathf.Max(
                            dynamic_average_headway, liftMinutes);

                        current_headway = Mathf.Max(
                            current_headway, liftMinutes);
                    }

                    // Calculate the new total times (in minutes and in working years)
                    float totalTimeAdaptive_min = effectiveTrips_ramp * current_headway;
                    float totalTimeFixed_min = effectiveTrips_ramp * dynamic_average_headway;

                    // Store the actual payload and headways after all physical limits.
                    if (exportZigZagEmbankment &&
                        rampMethod == RampMethodType.ZigZag)
                    {
                        zigRates[row] = (
                            effectiveHaulingMass,
                            dynamic_average_headway,
                            current_headway,
                            totalTimeFixed_min,
                            totalTimeAdaptive_min);
                    }

                    // EMB12G: Reuse the effective payload, lanes and physical headways.
                    // EMB16G: Share effective hauling parameters with Lehner.
                    if ((exportSpurredEmbankment && UseIndependentSpurredSpiral()) ||
                        (lhBuild != null && lehnerTransport))
                    {
                        spurredRates[row] = (
                            effectiveHaulingMass,
                            num_ramps_headways,
                            dynamic_average_headway,
                            current_headway);
                    }

                    // Store original transport times for Straight and Spiral.
                    if ((exportStraightEmbankment &&
                         rampMethod == RampMethodType.Straight &&
                         !SetBackStraightRamp) ||
                        (exportSpiralEmbankment && useExternalSpiral))
                    {
                        // Use equivalent stone mass before fractional block rounding.
                        double stoneT = (double)feasibleEquivalentBlocks
                            * massBlock / 1000.0;

                        emb3Rows[row] = (
                            stoneT,
                            totalTimeFixed_min,
                            totalTimeAdaptive_min,
                            useExternalSpiral ? spiralEntrances : 1);                        
                    }

                    // EMB10C: Store the original course throughput.
                    // Store the original course throughput for IER and Feasible.
                    if (((exportIEREmbankment &&
                          rampMethod == RampMethodType.Integrated) ||
                         (exportFeasibleEmbankment &&
                          rampMethod == RampMethodType.Feasible)) &&
                        optionRamp == 1)
                    {
                        emb3Rows[row] = ((double)feasibleEquivalentBlocks * massBlock / 1000.0,
                            totalTimeFixed_min, totalTimeAdaptive_min, num_ramps_headways);
                    }

                    float totalTimeAdaptive_years = totalTimeAdaptive_min / WorkingYearMinutes;
                    float totalTimeFixed_years = totalTimeFixed_min / WorkingYearMinutes;

                    // Row;blocks;up ramps;blocks per ramp;stone-hauling team;fixed headway(min);adaptative headway(min);total time(min);adaptative total time(min);total time(working years);adaptativive total time(working years)                        
                    csvheadwaywriter.WriteLine(row + ";" + bxi + ";" + num_ramps_headways + ";" + effectiveTrips_ramp.ToString("F2") + ";" + currentWorkers + ";" + dynamic_average_headway.ToString("F2") + ";" + current_headway.ToString("F2") + ";" + totalTimeFixed_min.ToString("F2") + ";" + totalTimeAdaptive_min.ToString("F2") + ";" + totalTimeFixed_years.ToString("F5") + ";" + totalTimeAdaptive_years.ToString("F5"));
                }

                // Feasible already stores the complete distance from the ground.
                bool straightTransport = hybridTransport || lehnerTransport ||
                     UsesStraightTransport(totalHeightUpToCurrentCourseTotal);
                bool spiralTransport = !straightTransport && (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Internal || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred);

                float old_lenght_ant = old_length;
                if (straightTransport)
                    old_length = 0;
                if (spiralTransport)
                    old_length = old_length_spiral;

                // Compare consecutive courses, including iteration boundaries.
                string blockDecrease = blockant > 0
                    ? (100.0 * (blockant - bxi) / blockant).ToString("F2") : "";

                string distanceChange = distant > 0
                    ? (100.0 * (distblocksrow - distant) / distant).ToString("F2") : "";

                string workChange = forceant > 0
                    ? (100.0 * (forceblocksrow - forceant) / forceant).ToString("F2") : "";

                // Report the effective IER inclination at each iteration start.
                float reportedRowAngle =
                    rampMethod == RampMethodType.Integrated && i == 0
                    ? radians_to_degrees(a2)
                    : radians_to_degrees(incliramprow);

                // Use the global course index for both console and text logs.
                string rowLog = $"  Row : {row}, blocks : {bxi}, ramp inclination : {reportedRowAngle:F2}"
                                    + $", Length ramp : {distramprow:F2}, distance blocks Km : {distblocksrow / 1000:F3}"
                    + $", force blocks (MJ): {forceblocksrow / 1000000:F3}";

                if (blockDecrease != "") rowLog += $", Decrement - blocks : {blockDecrease} %";
                if (distanceChange != "") rowLog += $", Distance : {distanceChange} %";
                if (workChange != "") rowLog += $", Force : {workChange} %";

                Debug.Log(rowLog);

                if (showInfoLevel)
                    writer.WriteLine(rowLog);

                if (showInfoRow)
                {
                    // Preserve the existing inclination convention at each iteration start.
                    var rowAngle = i == 0 && !useSpiralLength && !hybridTransport
                                    ? RampInclination
                                    : radians_to_degrees(incliramprow);

                    // Separate course, cumulative and iteration distances.
                    // Report the local distance separately from the cumulative route.
                    float rowLength = lehnerTransport
                        ? distramprow - old_length_spiral
                        : distramprow;
                    float iterationLength = useSpiralLength
                        ? spiralLength
                        : old_length + distramprow;

                    float iterationYaw = radians_to_degrees(a1);
                    float iterationAngle = radians_to_degrees(a2);

                    // Keep IER course and iteration measurements consistent.
                    if (rampMethod == RampMethodType.Integrated || useZigZagLength)
                    {
                        rowAngle = reportedRowAngle;
                        iterationLength = length;
                    }

                    if (hybridTransport)
                    {
                        bool feasibleStraight =
                            UsesStraightTransport(totalHeightUpToCurrentCourseTotal);

                        // Measure the distance travelled within the current iteration.
                        rowLength = feasibleStraight
                            ? totalHeightUpToCurrentCourse / Mathf.Sin(rampInclinationRad)
                            : distramprow - old_length_spiral;

                        iterationLength = length_spiral;

                        // Use the horizontal direction of the active transport route.
                        iterationYaw = feasibleStraight
                            ? StraightRampYawAngle
                            : radians_to_degrees(a1);

                        // Match the inclination reported in the iteration CSV.
                        iterationAngle = length_spiral > 0f
                            ? Mathf.Asin(Mathf.Clamp01(rampRise / length_spiral))
                            * Mathf.Rad2Deg
                            : 0f;

                        // No ramp orientation during lift-only iterations.
                        if (spurredLift && rampRise <= 0f)
                            iterationYaw = 0f;
                    }

                    // Always export 20 columns, leaving undefined percentages empty.
                    csvrowwriter.WriteLine($"{row};{bxi};{rowAngle:F2};{rowLength:F2};{old_length + distramprow:F2}"
                        + (rampMethod == RampMethodType.Straight
                            ? $";{StraightRampYawAngle:F2};{RampInclination:F2};{length:F2}"
                            : $";{iterationYaw:F2};{iterationAngle:F2};{iterationLength:F2}")
                        + $";{distblocksrow / 1000:F3};{distblocksramprow / 1000:F3};{(distblocksrow - distblocksramprow) / 1000:F3}"
                        + $";{forceblocksrow_total_total / 1000000:F3};{forceblocksrow_vert_total / 1000000:F3};{forceblocksrow_horiz_total / 1000000:F3}"
                        + $";{forceblocksrow_vert / 1000000:F3};{forceblocksrow_horiz / 1000000:F3};{forceblocksrow_total / 1000000:F3}"
                        + $";{blockDecrease};{distanceChange};{workChange}");
                }

                old_length = old_lenght_ant;
            }

            // corners
            if (DrawCasing)
            {
                if (lastCubeDrawn)
                    lastCubeDrawn.GetComponent<MeshRenderer>().material = m_Material_Blank;
                // corner 1                        
                GameObject corner1 = Instantiate(CornerPrefab, new Vector3(0, 0, 0), Quaternion.identity);
                corner1.transform.position = objParent.transform.position + new Vector3(-bs2 + sepi - bht2, height + bh2 + totalHeightUpToCurrentCourse, -bs2 + sepi - bht2);
                corner1.transform.rotation = Quaternion.Euler(0, 90, 0);
                /*if (objParent)
                    corner1.transform.parent = objParent.transform;*/
                corner1.transform.parent = row_gameObject.transform;
                corner1.tag = "Block";
                //corner1.transform.GetChild(0).GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                //corner1.transform.GetChild(1).GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                // corner 2                        
                GameObject corner2 = Instantiate(CornerPrefab, new Vector3(0, 0, 0), Quaternion.identity);
                corner2.transform.position = objParent.transform.position + new Vector3(bs2 - sepi + bht2, height + bh2 + totalHeightUpToCurrentCourse, -bs2 + sepi - bht2);
                corner2.transform.rotation = Quaternion.Euler(0, 0, 0);
                /*if (objParent)
                    corner2.transform.parent = objParent.transform;*/
                corner2.transform.parent = row_gameObject.transform;
                corner2.tag = "Block";
                //corner2.transform.GetChild(0).GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                //corner2.transform.GetChild(1).GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                // corner 3                       
                GameObject corner3 = Instantiate(CornerPrefab, new Vector3(0, 0, 0), Quaternion.identity);
                corner3.transform.position = objParent.transform.position + new Vector3(bs2 - sepi + bht2, height + bh2 + totalHeightUpToCurrentCourse, bs2 - sepi + bht2);
                corner3.transform.rotation = Quaternion.Euler(0, 270, 0);
                /*if (objParent)
                    corner3.transform.parent = objParent.transform;*/
                corner3.transform.parent = row_gameObject.transform;
                corner3.tag = "Block";
                //corner3.transform.GetChild(0).GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                //corner3.transform.GetChild(1).GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                // corner 4                        
                GameObject corner4 = Instantiate(CornerPrefab, new Vector3(0, 0, 0), Quaternion.identity);
                corner4.transform.position = objParent.transform.position + new Vector3(-bs2 + sepi - bht2, height + bh2 + totalHeightUpToCurrentCourse, bs2 - sepi + bht2);
                corner4.transform.rotation = Quaternion.Euler(0, 180, 0);
                /*if (objParent)
                    corner4.transform.parent = objParent.transform;*/
                corner4.transform.parent = row_gameObject.transform;
                corner4.tag = "Block";
                //corner4.transform.GetChild(0).GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                //corner4.transform.GetChild(1).GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
            }

            // Granite project 
            ProcessGraniteCalculations(row_ori + i, currentCourseHeight);

            // old value
            blockant = bxi;
            distant = distblocksrow;
            forceant = forceblocksrow;
            inclirampant = incliramprow;
            // sumatory
            distblocks += distblocksrow;
            distblocksramp += distblocksramprow;
            forceblocks += forceblocksrow;
            forceblocksramp += forceblocksramprow;
            distramprow_last = distramprow;
            row++;
            if (DrawUntilRow && row > DrawRow)
                break;
        }        

        if (showInfoLevelTotal)
        {
            Debug.Log("Blocks per level : " + biter + ", distance blocks per level : " + distblocks + ", force blocks per level : " + forceblocks + ", force blocks ramp per level : " + forceblocksramp + ", % force ramp per level : " + (forceblocks > 0.0 ? forceblocksramp * 100.0 / forceblocks : 0.0) + ", Total height : " + (height + h) + ", rows : " + row);
            writer.WriteLine("Blocks per level : " + biter + ", distance blocks per level : " + distblocks + ", force blocks per level : " + forceblocks + ", force blocks ramp per level : " + forceblocksramp + ", % force ramp per level : " + (forceblocks > 0.0 ? forceblocksramp * 100.0 / forceblocks : 0.0) + ", Total height : " + (height + h) + ", rows : " + row);
        }
        if (beforeBlocks > 0 && showInfoLevelDec)
        {
            // Calculate percentage decreases relative to the previous iteration.
            string PercentageDecrease(double previous, double current)
            {
                return previous > 0.0
                    ? (100.0 * (previous - current) / previous).ToString("F2")
                    : "N/A";
            }

            string decrementLog =
                $"Decrement: Blocks per level : {PercentageDecrease(beforeBlocks, biter)} %, " +
                $"distance blocks per level : {PercentageDecrease(beforeDistance, distblocks)} %, " +
                $"force blocks per level : {PercentageDecrease(beforeForce, forceblocks)} %";

            Debug.Log(decrementLog);
            writer.WriteLine(decrementLog);
        }
        
        totalForce += forceblocks;
        totalForceRamp += forceblocksramp;
        totalLength += distblocks;
        totalLengthRamp += distblocksramp;

        // Use the physical ramp width for the Feasible drawing limit.
        float minBaseSize = feasibleTransport
            ? feasibleSpiralWidth * 2f
            : blockwide * holeWide * 2;
        if (Method4Ramp && minBaseSize < minBaseSize4Ramps)
            minBaseSize = minBaseSize * 2;

        // Use the actual ramp width for the final single-ramp IER phase.
        if (rampMethod == RampMethodType.Integrated &&
            optionRamp == 1 &&
            base_size <= minBaseSize2Ramps)
        {
            int activeHoleWidth = height > heightChangeRampConf
                ? holeWide2
                : holeWide;

            minBaseSize = 2f * blockwide * activeHoleWidth;
        }

        // Report the end of the geometrically supported IER ramp sequence.
        if (rampMethod == RampMethodType.Integrated &&
            base_size > minBaseSize &&
            new_base_size <= minBaseSize)
        {
            string msg = $"IER size limit: height {height + h:F2} m, geometric path {old_length + length:F3} m";
            Debug.Log(msg);
            writer?.WriteLine(msg);
            // Store the final IER entrance for subsequent vertical lifting.
            if (optionRamp == 1)
            {
                float corner = new_base_size * 0.5f;

                int finalFace = (level + (int)SingleRampFaceStart + 2) % 4;

                ierLiftOrigin = Quaternion.Euler(0f, finalFace * 90f, 0f)
                    * new Vector3(corner, height + h, -corner);

                string liftMessage =
                    $"IER lifting phase starts at {height + h:F3} m, " +
                    $"entrance: {ierLiftOrigin.Value:F3}";

                Debug.Log(liftMessage);
                writer?.WriteLine(liftMessage);
            }
        }

        // LH9: Store the actual upper endpoint of the fourth wrap.
        if (lehnerTransport && real_level == 4 && ch == plannedCourses &&
            path_wide == 0f && separation == 0f && blockheight > 0f &&
            !(selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) &&
            !(selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights))
        {
            float tip = bs2_spiral - plannedSetback;

            ierLiftOrigin = Quaternion.Euler(0f, (level % 4) * 90f, 0f)
                * new Vector3(tip, height + h, -tip);
        }

        // --- COMPREHENSIVE METRICS CALCULATION (EDGE, PROGRESSION, VOLUME & MASS) ---
        float currentLevelMinHeight = height;
        float currentLevelMaxHeight = height + h;

        // Lower and upper 3D corners for this level
        float halfBaseCurrent = base_size / 2f;
        Vector3 lowerCorner3D = objParent.transform.position + new Vector3(halfBaseCurrent, currentLevelMinHeight, -halfBaseCurrent);

        float halfBaseNext = new_base_size / 2f;
        Vector3 upperCorner3D = objParent.transform.position + new Vector3(halfBaseNext, currentLevelMaxHeight, -halfBaseNext);

        // Exact 3D Euclidean distance of the edge segment
        float edgeSegmentLength = Vector3.Distance(lowerCorner3D, upperCorner3D);

        // Full pyramid true edge length
        float halfBaseTotal = BaseSize / 2f;
        // Keep the reference edge consistent with the constructed slope.
        float edgeHeight = rampMethod == RampMethodType.Spiral && optionRamp == 1
            ? halfBaseTotal * pyramid_inclination_tg
            : Height;

        float fullPyramidEdgeLength = Mathf.Sqrt(
            2f * halfBaseTotal * halfBaseTotal + edgeHeight * edgeHeight);
        float ratioToTotal = edgeSegmentLength / fullPyramidEdgeLength;

        // Progression ratio relative to previous iteration
        float progressionRatio = 0f;
        if (iterationEdgeMetricsList != null && iterationEdgeMetricsList.Count > 0)
        {
            float previousSegmentLength = iterationEdgeMetricsList[iterationEdgeMetricsList.Count - 1].edgeSegmentLength;
            if (previousSegmentLength > 0f)
            {
                progressionRatio = edgeSegmentLength / previousSegmentLength;
            }
        }

        // Volume of the truncated pyramid frustum for this level
        float b11 = base_size;
        float b2 = new_base_size;
        float levelHeight = h;
        float levelVolume = (levelHeight / 3f) * ((b11 * b11) + (b2 * b2) + (b11 * b2));

        // Estimated stone mass calculation (limestone density based on block settings)
        float blockVolEstimate = blockwide * blockwide * blockheight;
        float stoneDensity = (blockVolEstimate > 0f) ? (massBlock / blockVolEstimate) : 2270f;
        float levelMassTons = (levelVolume * stoneDensity) / 1000f;

        // Cumulative volume calculation
        float previousCumulativeVol = (iterationEdgeMetricsList != null && iterationEdgeMetricsList.Count > 0) ?
            iterationEdgeMetricsList[iterationEdgeMetricsList.Count - 1].cumulativeVolume : 0f;
        float cumulativeVolume = previousCumulativeVol + levelVolume;

        // ESTIMATED TOTAL FINAL VOLUME (Based on base size and height of the current run)
        // Using the geometric frustum/pyramid volume of the initial base to serve as a normalized 100% reference scale,
        // or we can compute relative percentages after collection. To make it relative to the theoretical total built volume:
        float theoreticalTotalVolume = (BaseSize * BaseSize * Height) / 3f;

        // Safety guard to prevent division by zero or out-of-bounds percentage capping
        float volumePercentage = (theoreticalTotalVolume > 0f) ? (levelVolume / theoreticalTotalVolume) * 100f : 0f;
        float cumulativePercentage = theoreticalTotalVolume > 0f ? 100f * (cumulativeVolume / theoreticalTotalVolume) : 0f;

        IterationEdgeMetrics iterMetrics = new IterationEdgeMetrics
        {
            iterationIndex = level + 1,
            minHeight = currentLevelMinHeight,
            maxHeight = currentLevelMaxHeight,
            edgeSegmentLength = edgeSegmentLength,
            sampleCornerPoint3D = upperCorner3D,
            ratioToTotalEdge = ratioToTotal,
            progressionRatio = progressionRatio,
            levelVolume = levelVolume,
            cumulativeVolume = cumulativeVolume,
            volumePercentage = volumePercentage,
            cumulativePercentage = cumulativePercentage,
            estimatedMassTons = levelMassTons
        };

        if (iterationEdgeMetricsList == null) iterationEdgeMetricsList = new List<IterationEdgeMetrics>();
        iterationEdgeMetricsList.Add(iterMetrics);
        
        // Use the external ramp footprint for the Feasible size limit.
        float drawBaseSize = feasibleTransport
            ? base_size_spiral
            : base_size;

        // do not draw ramps if the base size is too small
        if (!auxiliaryLift && showRamps && rampMethod != RampMethodType.Straight &&
            !UseIndependentSpurredSpiral() &&
            drawBaseSize > minBaseSize)
        {
            if (progressBar && !Sequenced)
            {
                progressBar.Show("Drawing ramps at iteration " + (level + 1));
                yield return null;
            }

            int rampFace = 0;
            if (SingleRampFaceStart == RampPositionFace.NorthFace)
                rampFace = 2;
            else
            if (SingleRampFaceStart == RampPositionFace.EastFace)
                rampFace = 3;
            else
            if (SingleRampFaceStart == RampPositionFace.SouthFace)
                rampFace = 0;
            else
            if (SingleRampFaceStart == RampPositionFace.WestFace)
                rampFace = 1;

            // Reuse the transport geometry calculated for this iteration.
            if (useSpiralLength)
            {
                spiralDrawLength = spiralLength;
                spiralDrawHeight = h;
                spiralDrawSetback = sep_spiral;
                spiralDrawFraction = (float)ch / plannedCourses;
                // Store the actual course range of the current segment.
                buildFirst = row_ori;
                buildLast = row_ori + ch - 1;
            }

            // Reuse the mathematical inclination of the IER segment.
            float? ierFloorAngle =
                rampMethod == RampMethodType.Integrated &&
                optionRamp == 1 &&
                HeightCornerInitialRamp == 0f &&
                HeightCornerInitialRamp2 == 0f &&
                HeightCornerInitialRamp3 == 0f &&
                HeightCornerInitialRamp4 == 0f
                    ? a2
                    : (float?)null;

            // draw ramps
            if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Lehner)
            {
                if ((Method4Ramp || Method2Ramp) && minBaseSize2Ramps < base_size)
                    Draw4Ramps(level, base_size_spiral, height, h, sep, length + blockwide * spiralRampSeparation,
                                row, last_sepi, last_length, last_h, last_v0, last_v1, ierFloorAngle);  
                else
                    DrawRamps(level, base_size_spiral, height, h_spiral, sep_spiral, length + blockwide * spiralRampSeparation,
                                row, last_sepi, last_length, last_h, last_v0, last_v1, ierFloorAngle);
            }
            else
            if (rampMethod == RampMethodType.Internal)
                DrawRamps(level, base_size - (blockwide + 1) * spiralRampSeparation, height, h_spiral, sep_spiral, length - blockwide * spiralRampSeparation,
                        row, last_sepi, last_length, last_h, last_v0, last_v1, ierFloorAngle);
            else
            if (feasibleTransport)
            {
                // Use the same geometry as the Feasible transport calculations.
                DrawRamps(level + rampFace, base_size_spiral, height,
                    h, plannedSetback, feasibleSpiralLength,
                    row, last_sepi, last_length, last_h, last_v0, last_v1, ierFloorAngle);
            }
            else if (rampMethod == RampMethodType.Feasible ||
                     rampMethod == RampMethodType.Spurred)
            {
                DrawRamps(level + rampFace,
                    base_size + (blockwide + 1) * spiralRampSeparation,
                    height, h_spiral, sep_spiral,
                    length + blockwide * spiralRampSeparation,
                    row, last_sepi, last_length, last_h, last_v0, last_v1, ierFloorAngle);
            }
            else
            if (rampMethod == RampMethodType.ZigZag)
                // Match the rendered ZigZag segment to the transport geometry.
                DrawRamps(level + rampFace, base_size_spiral,
                    height, h_spiral, sep_spiral,
                    useZigZagLength ? spiralLength : length - blockwide,
                    row, last_sepi, last_length, last_h, last_v0, last_v1,
                    useZigZagLength ? spiralAngle : ierFloorAngle,
                    zigStartRow: row_ori,
                    zigFrom: zigFrom, zigTo: zigTo);
            else
            if ((Method4Ramp || Method2Ramp) && minBaseSize2Ramps < base_size)
            {
                // 2-ramps for minimum size - ramps on opposite sides
                if (Method4Ramp && minBaseSize4Ramps > base_size)
                {
                    DrawRamps(level + rampFace, base_size - 2 * blockwide, height, h, sep, length - blockwide,
                            row, last_sepi, last_length, last_h, last_v0, last_v1, ierFloorAngle);
                    DrawRamps(level + (rampFace + 2) % 4, base_size - 2 * blockwide, height, h, sep, length - blockwide,
                            row, last_sepi, last_length, last_h, last_v0, last_v1, ierFloorAngle);
                }
                // 2-4-ramps
                else
                    if (MethodInsideRamp)
                        Draw4Ramps(level + rampFace, base_size - 2 * blockwide, height, h, sep, length - blockwide,
                                    row, last_sepi, last_length, last_h, last_v0, last_v1,  ierFloorAngle);
                    else
                        Draw4Ramps(level + rampFace, base_size, height, h, sep, length,
                                row, last_sepi, last_length, last_h, last_v0, last_v1, ierFloorAngle);
            }
            else
            {
                if (MethodInsideRamp)
                    DrawRamps(level + rampFace, base_size - 2 * blockwide, height, h, sep, length - blockwide,
                            row, last_sepi, last_length, last_h, last_v0, last_v1, ierFloorAngle);
                else
                    DrawRamps(level + rampFace, base_size, height, h, sep, length,
                            row, last_sepi, last_length, last_h, last_v0, last_v1, ierFloorAngle);                    
            }
        }        

        // show granite block King's Chamber
        if (rampMethod == RampMethodType.Integrated && DrawGranite && DrawUntilRow && (row + 1 > DrawRow) && !exportPyramidObj && !isRigidBody)
        {
            GameObject granite_gameObject = new GameObject();
            granite_gameObject.name = "Terrace_" + level+"_"+ row;
            granite_gameObject.transform.parent = objParent.transform;
            granite_gameObject.isStatic = isStatic;
            if (Sequenced)
                granite_gameObject = objParent;

            List<Vector3> usedPositions = new List<Vector3>();
            float minDistanceX = 1.4f;
            float minDistanceZ = 4.1f;
            float margin = 0.5f;
            Vector3 realBlockSize = graniteRockPrefab1.transform.localScale;

            if ((heightGranite < maxHeightGraniteRock) && (heightGranite > 0))
            {
                int numOfGraniteRock1Def = numOfGraniteRock1;
                int numOfGraniteRock2Def = numOfGraniteRock2;
                if (heightGranite > minHeightGraniteRock)
                {
                    numOfGraniteRock1Def = (int)UnityEngine.Random.Range((maxHeightGraniteRock - heightGranite) * numOfGraniteRock1 / maxHeightGraniteRock, numOfGraniteRock1);
                    numOfGraniteRock2Def = (int)UnityEngine.Random.Range((maxHeightGraniteRock - heightGranite) * numOfGraniteRock2 / maxHeightGraniteRock, numOfGraniteRock2);
                }                 

                if (numOfGraniteRock1Def > 0 && graniteRockPrefab1)
                {
                    // Instantiate a temporary block at the origin to calculate its real bounds
                    GameObject tempBlock = Instantiate(graniteRockPrefab1, Vector3.zero, Quaternion.identity);
                    tempBlock.SetActive(false); // Hide it so it doesn't interfere with rendering

                    // Find ALL Renderers in the root object and all its children
                    Renderer[] renderers = tempBlock.GetComponentsInChildren<Renderer>();

                    // Create an empty bounding box (Bounds) at the object's position
                    Bounds totalBounds = new Bounds(tempBlock.transform.position, Vector3.zero);
                    bool hasBounds = false;

                    foreach (Renderer ren in renderers)
                    {
                        if (hasBounds)
                        {
                            // 'Encapsulate' expands the bounds to include this child's bounding box
                            totalBounds.Encapsulate(ren.bounds);
                        }
                        else
                        {
                            totalBounds = ren.bounds;
                            hasBounds = true;
                        }
                    }

                    // If it has no meshes (e.g., only invisible colliders), fallback to default local scale
                    realBlockSize = hasBounds ? totalBounds.size : graniteRockPrefab1.transform.localScale;

                    // We now have the exact measurement in 3D space. Destroy the temporary object immediately.
                    Destroy(tempBlock);

                    minDistanceX = realBlockSize.x + margin;
                    minDistanceZ = realBlockSize.z + margin;

                    for (int i = 0; i < numOfGraniteRock1Def; i++)
                    {
                        GameObject objGranite = null;
                        // Try to find a non-overlapping position
                        Vector3 spawnPos = Vector3.zero;
                        bool positionFound = false;
                        int attempts = 0;
                        int maxAttempts = 30; // maximum attempts to find a position
                        
                        // Dimensions for OverlapBox
                        //Vector3 halfExtents = graniteRockPrefab1.transform.localScale / 2f * 0.9f;
                        Vector3 halfExtents = new Vector3(1.3f,1.3f,4.0f) / 2f * 0.9f;  // size 10 t block                       

                        while (!positionFound && attempts < maxAttempts)
                        {
                            spawnPos = GetRandomPositionOnTerrace(row, new_base_size, heightGranite, graniteRockPrefab1.transform.localScale.y);

                            /*Collider[] colliders = Physics.OverlapBox(spawnPos, halfExtents, Quaternion.identity, blockLayer);

                            if (colliders.Length == 0)
                            {
                                positionFound = true;
                            }*/

                            // Assume the position is valid until proven otherwise
                            if (!positionFound)
                            {
                                bool overlaps = false;
                                foreach (Vector3 usedPos in usedPositions)
                                {
                                    float distX = Mathf.Abs(spawnPos.x - usedPos.x);
                                    float distZ = Mathf.Abs(spawnPos.z - usedPos.z);

                                    // Simple distance check (much faster than physics calculations)
                                    if (distX < minDistanceX*2 && distZ < minDistanceZ*2)
                                    {
                                        overlaps = true;
                                        break;
                                    }
                                }

                                if (!overlaps)
                                {
                                    positionFound = true;
                                    usedPositions.Add(spawnPos); // Store the valid position
                                }
                            }                           

                            attempts++;
                        }

                        // if no position found after max attempts, use the last calculated position (it will overlap, but better than not placing it)
                        objGranite = Instantiate(graniteRockPrefab1, spawnPos, Quaternion.identity);
                        objGranite.transform.parent = granite_gameObject.transform;
                    }
                }
                if (numOfGraniteRock2Def > 0 && graniteRockPrefab2)
                {
                    // Instantiate a temporary block at the origin to calculate its real bounds
                    GameObject tempBlock = Instantiate(graniteRockPrefab2, Vector3.zero, Quaternion.identity);
                    tempBlock.SetActive(false); // Hide it so it doesn't interfere with rendering

                    // Find ALL Renderers in the root object and all its children
                    Renderer[] renderers = tempBlock.GetComponentsInChildren<Renderer>();

                    // Create an empty bounding box (Bounds) at the object's position
                    Bounds totalBounds = new Bounds(tempBlock.transform.position, Vector3.zero);
                    bool hasBounds = false;

                    foreach (Renderer ren in renderers)
                    {
                        if (hasBounds)
                        {
                            // 'Encapsulate' expands the bounds to include this child's bounding box
                            totalBounds.Encapsulate(ren.bounds);
                        }
                        else
                        {
                            totalBounds = ren.bounds;
                            hasBounds = true;
                        }
                    }

                    // If it has no meshes (e.g., only invisible colliders), fallback to default local scale
                    realBlockSize = hasBounds ? totalBounds.size : graniteRockPrefab2.transform.localScale;

                    // We now have the exact measurement in 3D space. Destroy the temporary object immediately.
                    Destroy(tempBlock);

                    minDistanceX = realBlockSize.x + margin;
                    minDistanceZ = realBlockSize.z + margin;

                    for (int i = 0; i < numOfGraniteRock2Def; i++)
                    {
                        GameObject objGranite = null;
                        // Try to find a non-overlapping position
                        Vector3 spawnPos = Vector3.zero;
                        bool positionFound = false;
                        int attempts = 0;
                        int maxAttempts = 30; // maximum attempts to find a position

                        // Dimensions for OverlapBox
                        //Vector3 halfExtents = graniteRockPrefab2.transform.localScale / 2f * 0.9f;
                        Vector3 halfExtents = new Vector3(1.3f, 1.8f, 8.0f) / 2f * 0.9f;  // size 70 t block

                        minDistanceX = 1.8f;
                        minDistanceZ = 8.5f;

                        while (!positionFound && attempts < maxAttempts)
                        {
                            spawnPos = GetRandomPositionOnTerrace(row, new_base_size, heightGranite, graniteRockPrefab2.transform.localScale.y);

                            /*Collider[] colliders = Physics.OverlapBox(spawnPos, halfExtents, Quaternion.identity, blockLayer);

                            if (colliders.Length == 0)
                            {
                                positionFound = true;
                            }*/

                            // Assume the position is valid until proven otherwise
                            if (!positionFound)
                            {
                                bool overlaps = false;
                                foreach (Vector3 usedPos in usedPositions)
                                {
                                    float distX = Mathf.Abs(spawnPos.x - usedPos.x);
                                    float distZ = Mathf.Abs(spawnPos.z - usedPos.z);

                                    // Simple distance check (much faster than physics calculations)
                                    if (distX < minDistanceX*2 && distZ < minDistanceZ*2)
                                    {
                                        overlaps = true;
                                        break;
                                    }
                                }

                                if (!overlaps)
                                {
                                    positionFound = true;
                                    usedPositions.Add(spawnPos); // Store the valid position
                                }
                            }

                            attempts++;
                        }

                        // if no position found after max attempts, use the last calculated position (it will overlap, but better than not placing it)
                        objGranite = Instantiate(graniteRockPrefab2, spawnPos, Quaternion.identity);
                        objGranite.transform.parent = granite_gameObject.transform;
                    }
                }
            }
            // limestone meghalitic blocks
            if ((heightGranite < maxHeightGraniteRock2) && (heightGranite > 0))
            {
                int numOfGraniteRock3Def = numOfGraniteRock3;
                if (heightGranite > minHeightGraniteRock)
                {
                    numOfGraniteRock3Def = (int)UnityEngine.Random.Range((maxHeightGraniteRock2 - heightGranite) * numOfGraniteRock3 / maxHeightGraniteRock2, numOfGraniteRock3);
                }

                if (numOfGraniteRock3Def > 0 && graniteRockPrefab3)
                {
                    // Instantiate a temporary block at the origin to calculate its real bounds
                    GameObject tempBlock = Instantiate(graniteRockPrefab3, Vector3.zero, Quaternion.identity);
                    tempBlock.SetActive(false); // Hide it so it doesn't interfere with rendering

                    // Find ALL Renderers in the root object and all its children
                    Renderer[] renderers = tempBlock.GetComponentsInChildren<Renderer>();

                    // Create an empty bounding box (Bounds) at the object's position
                    Bounds totalBounds = new Bounds(tempBlock.transform.position, Vector3.zero);
                    bool hasBounds = false;

                    foreach (Renderer ren in renderers)
                    {
                        if (hasBounds)
                        {
                            // 'Encapsulate' expands the bounds to include this child's bounding box
                            totalBounds.Encapsulate(ren.bounds);
                        }
                        else
                        {
                            totalBounds = ren.bounds;
                            hasBounds = true;
                        }
                    }

                    // If it has no meshes (e.g., only invisible colliders), fallback to default local scale
                    realBlockSize = hasBounds ? totalBounds.size : graniteRockPrefab3.transform.localScale;

                    // We now have the exact measurement in 3D space. Destroy the temporary object immediately.
                    Destroy(tempBlock);

                    minDistanceX = realBlockSize.x + margin;
                    minDistanceZ = realBlockSize.z + margin;

                    for (int i = 0; i < numOfGraniteRock3Def; i++)
                    {
                        GameObject objGranite = null;
                        // Try to find a non-overlapping position
                        Vector3 spawnPos = Vector3.zero;
                        bool positionFound = false;
                        int attempts = 0;
                        int maxAttempts = 30; // maximum attempts to find a position

                        // Dimensions for OverlapBox
                        //Vector3 halfExtents = graniteRockPrefab3.transform.localScale / 2f * 0.9f;
                        Vector3 halfExtents = new Vector3(1.3f, 1.3f, 7.0f) / 2f * 0.9f;  // size 50 t block

                        minDistanceX = 1.8f;
                        minDistanceZ = 7.5f;

                        while (!positionFound && attempts < maxAttempts)
                        {
                            spawnPos = GetRandomPositionOnTerrace(row, new_base_size, heightGranite, graniteRockPrefab3.transform.localScale.y);

                            /*Collider[] colliders = Physics.OverlapBox(spawnPos, halfExtents, Quaternion.identity, blockLayer);

                            if (colliders.Length == 0)
                            {
                                positionFound = true;
                            }*/

                            // Assume the position is valid until proven otherwise
                            if (!positionFound)
                            {
                                bool overlaps = false;
                                foreach (Vector3 usedPos in usedPositions)
                                {
                                    float distX = Mathf.Abs(spawnPos.x - usedPos.x);
                                    float distZ = Mathf.Abs(spawnPos.z - usedPos.z);

                                    // Simple distance check (much faster than physics calculations)
                                    if (distX < minDistanceX*2 && distZ < minDistanceZ*2)
                                    {
                                        overlaps = true;
                                        break;
                                    }
                                }

                                if (!overlaps)
                                {
                                    positionFound = true;
                                    usedPositions.Add(spawnPos); // Store the valid position
                                }
                            }

                            attempts++;
                        }

                        // if no position found after max attempts, use the last calculated position (it will overlap, but better than not placing it)
                        objGranite = Instantiate(graniteRockPrefab3, spawnPos, Quaternion.identity);
                        objGranite.transform.parent = granite_gameObject.transform;
                    }
                }
            }

            if (piramidon)
            {               
                if (row % 2 == 0)
                {
                    GameObject objPiramidon = Instantiate(piramidon, objParent.transform.position + new Vector3(UnityEngine.Random.Range(horizontalTransferDistanceMeters, new_base_size / 4), heightGranite + 1, UnityEngine.Random.Range(horizontalTransferDistanceMeters, new_base_size / 4)), Quaternion.identity);
                    //objPiramidon.transform.parent = objParent.transform;
                    objPiramidon.transform.parent = granite_gameObject.transform;
                    objPiramidon.transform.rotation = Quaternion.Euler(275, 0, 0);
                }
                else
                if (row % 2 == 1)
                {
                    GameObject objPiramidon = Instantiate(piramidon, objParent.transform.position + new Vector3(UnityEngine.Random.Range(horizontalTransferDistanceMeters, new_base_size / 4), heightGranite + 1, -UnityEngine.Random.Range(horizontalTransferDistanceMeters, new_base_size / 4)), Quaternion.identity);
                    //objPiramidon.transform.parent = objParent.transform;
                    objPiramidon.transform.parent = granite_gameObject.transform;
                    objPiramidon.transform.rotation = Quaternion.Euler(275, 0, 0);
                }
            }   

            // setup ramps course
            if (courseRampPrefab)
            {
                currentCourseHeight = blockheight;
                // uses thickness from Khufu courses
                if ((selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) || (selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights))
                        currentCourseHeight = GetBlockHeightForRow(DrawRow + 1);                                    

                Vector3 DesiredSize = new Vector3(horizontalTransferDistanceMeters, currentCourseHeight, 3.0f);

                Debug.Log(" capstanOperators10t: " + capstanOperators10t +
                          " capstanOperators40t: " + capstanOperators40t +
                          " capstanOperators50t: " + capstanOperators50t +
                          " capstanOperators60t: " + capstanOperators60t +
                          " capstanOperators70t: " + capstanOperators70t +
                          " capstanOperators80t: " + capstanOperators80t);

                int capstanOperators = (capstanOperators10t + capstanOperators40t + capstanOperators50t + capstanOperators60t + capstanOperators70t + capstanOperators80t) / 6;
                if (DrawGranitePullers == DrawGranitePullers.pullers10t) capstanOperators = capstanOperators10t;
                if (DrawGranitePullers == DrawGranitePullers.pullers40t) capstanOperators = capstanOperators40t;
                if (DrawGranitePullers == DrawGranitePullers.pullers50t) capstanOperators = capstanOperators50t;
                if (DrawGranitePullers == DrawGranitePullers.pullers60t) capstanOperators = capstanOperators60t;
                if (DrawGranitePullers == DrawGranitePullers.pullers70t) capstanOperators = capstanOperators70t;
                if (DrawGranitePullers == DrawGranitePullers.pullers80t) capstanOperators = capstanOperators80t;

                Debug.Log(" totalPullers10t: " + totalPullers10t +
                          " totalPullers40t: " + totalPullers40t +
                          " totalPullers50t: " + totalPullers50t +
                          " totalPullers60t: " + totalPullers60t +
                          " totalPullers70t: " + totalPullers70t +
                          " totalPullers80t: " + totalPullers80t);

                int totalPullers = (totalPullers10t + totalPullers40t + totalPullers50t + totalPullers60t + totalPullers70t + totalPullers80t) / 6;
                if (DrawGranitePullers == DrawGranitePullers.pullers10t) totalPullers = totalPullers10t;
                if (DrawGranitePullers == DrawGranitePullers.pullers40t) totalPullers = totalPullers40t;
                if (DrawGranitePullers == DrawGranitePullers.pullers50t) totalPullers = totalPullers50t;
                if (DrawGranitePullers == DrawGranitePullers.pullers60t) totalPullers = totalPullers60t;
                if (DrawGranitePullers == DrawGranitePullers.pullers70t) totalPullers = totalPullers70t;
                if (DrawGranitePullers == DrawGranitePullers.pullers80t) totalPullers = totalPullers80t;

                // draw half setup ramps
                for (int i = 0; i < setupTimePerCourseGroups / 2; i++)
                {

                    if (row % 2 == 0)
                    {
                        GameObject objSetupRamp = Instantiate(courseRampPrefab, objParent.transform.position + new Vector3(horizontalTransferDistanceMeters / 2 - blockwide, heightGranite + 0.3f, UnityEngine.Random.Range(horizontalTransferDistanceMeters, new_base_size / 4)), Quaternion.identity);
                        objSetupRamp.transform.parent = granite_gameObject.transform;
                        objSetupRamp.transform.localScale = DesiredSize;
                        objSetupRamp.transform.Rotate(0, 0, -mezzanineRampAngleDegrees, Space.World);
                        // bollards
                        GameObject woodencyl1 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        woodencyl1.name = "Course_Ramp_wooden_cylinder_" + level + "_" + row + "_1";
                        woodencyl1.transform.position = objSetupRamp.transform.position + new Vector3(-(horizontalTransferDistanceMeters/2 + 0.5f), 1.0f, 1.75f);
                        //woodencyl1.transform.localRotation = Quaternion.Euler(130.0f, -14.0f, 23.0f);
                        woodencyl1.transform.localScale = new Vector3(0.3f, 2.0f, 0.3f);
                        woodencyl1.transform.parent = granite_gameObject.transform;
                        woodencyl1.GetComponent<MeshRenderer>().material = m_Material_wood;
                        woodencyl1.isStatic = true;
                        GameObject woodencyl2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        woodencyl2.name = "Course_Ramp_wooden_cylinder_" + level + "_" + row + "_2";
                        woodencyl2.transform.position = objSetupRamp.transform.position + new Vector3(-(horizontalTransferDistanceMeters / 2 + 0.5f), 1.0f, -1.75f);
                        //woodencyl2.transform.localRotation = Quaternion.Euler(130.0f, -14.0f, 23.0f);
                        woodencyl2.transform.localScale = new Vector3(0.3f, 2.0f, 0.3f);
                        woodencyl2.transform.parent = granite_gameObject.transform;
                        woodencyl2.GetComponent<MeshRenderer>().material = m_Material_wood;
                        woodencyl2.isStatic = true;

                        // draw egyptian only in the first ramp
                        if (DrawEgyptians && Egyptian_body && i == 0)
                        {
                            GameObject workers_gameObject = new GameObject();
                            workers_gameObject.name = "Team_Granite_" + level;
                            workers_gameObject.transform.parent = granite_gameObject.transform;
                            workers_gameObject.isStatic = true;
                            if (Sequenced)
                                workers_gameObject = objParent;

                            // draw capstan Operators
                            if (useCapstan)
                            for (int j = 0; j < capstanOperators / 6; j++)
                            {
                                // left hand
                                GameObject Egyptian = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 1.0f, 0), Quaternion.identity);
                                Egyptian.name = "Egyptian_granite_left_" + level + "_" + row + "_" + i + "_" + j +"_1";
                                Egyptian.transform.position = woodencyl1.transform.position + new Vector3(-distancePullersX, 0, (1.75f + j * distancePullersZ));
                                //Egyptian.transform.localRotation = Quaternion.Euler(RampInclination, RampInclination + 180f, 0.0f);
                                Egyptian.transform.parent = workers_gameObject.transform;
                                Egyptian.isStatic = true;
                                // right hand
                                GameObject Egyptian2 = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 1.0f, 0), Quaternion.identity);
                                Egyptian2.name = "Egyptian_granite_right_" + level + "_" + row + "_" + i + j + "_2";
                                Egyptian2.transform.position = woodencyl1.transform.position + new Vector3(-distancePullersX*2, 0, (1.75f + j * distancePullersZ));
                                //Egyptian2.transform.localRotation = Quaternion.Euler(RampInclination, RampInclination + 180f, 0.0f);
                                Egyptian2.transform.parent = workers_gameObject.transform;
                                Egyptian2.isStatic = true;
                                // right hand 2
                                GameObject Egyptian6 = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                Egyptian6.name = "Egyptian_granite_right_" + level + "_" + row + "_" + i + "_" + j + "_3";
                                Egyptian6.transform.position = woodencyl1.transform.position + new Vector3(-distancePullersX*3, 0, ( 1.75f + j * distancePullersZ));
                                Egyptian6.transform.parent = workers_gameObject.transform;
                                Egyptian6.isStatic = true;

                                // left hand
                                GameObject Egyptian3 = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                Egyptian3.name = "Egyptian_granite_left_" + level + "_" + row + "_" + i + "_" + j + "_4";
                                Egyptian3.transform.position = woodencyl2.transform.position + new Vector3(-distancePullersX, 0, -(1.75f + j * distancePullersZ));
                                Egyptian3.transform.localRotation = Quaternion.Euler(0.0f, 180f, 0.0f);
                                Egyptian3.transform.parent = workers_gameObject.transform;
                                Egyptian3.isStatic = true;
                                // right hand
                                GameObject Egyptian4 = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                Egyptian4.name = "Egyptian_granite_right_" + level + "_" + row + "_" + i + "_" + j + "_5";
                                Egyptian4.transform.position = woodencyl2.transform.position + new Vector3(-distancePullersX*2, 0f, -(1.75f + j * distancePullersZ));
                                Egyptian4.transform.localRotation = Quaternion.Euler(0.0f, 180f, 0.0f);
                                Egyptian4.transform.parent = workers_gameObject.transform;
                                Egyptian4.isStatic = true;
                                // right hand 2
                                GameObject Egyptian5 = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                Egyptian5.name = "Egyptian_granite_right_" + level + "_" + row + "_" + i + "_" + j + "_6";
                                Egyptian5.transform.position = woodencyl2.transform.position + new Vector3(-distancePullersX*3, 0, -(1.75f + j * distancePullersZ));
                                Egyptian5.transform.localRotation = Quaternion.Euler(0.0f, 180f, 0.0f);
                                Egyptian5.transform.parent = workers_gameObject.transform;
                                Egyptian5.isStatic = true;
                            }

                            // draw Pullers
                            int numPullersXRope = totalPullers / NumberOfRopesGroups;
                            for (int j = 0; j < NumberOfRopesGroups; j++)
                            {
                                for (int k = 0; k < numPullersXRope; k++)
                                {
                                    GameObject Egyptian = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                    Egyptian.name = "Egyptian_granite_puller_" + level + "_" + row + "_" + i + "_" + j + "_" + k;
                                    Egyptian.transform.position = (woodencyl1.transform.position + woodencyl2.transform.position) / 2 + new Vector3(- (5.0f + k * distancePullersX), 0, (NumberOfRopesGroups / 2 - j) * distancePullersZ);
                                    Egyptian.transform.localRotation = Quaternion.Euler(0, 270f, 0.0f);
                                    Egyptian.transform.parent = workers_gameObject.transform;
                                    Egyptian.isStatic = true;
                                }
                            }
                        }
                    }
                    else
                    if (row % 2 == 1)
                    {
                        GameObject objSetupRamp = Instantiate(courseRampPrefab, objParent.transform.position + new Vector3(horizontalTransferDistanceMeters / 2, heightGranite + 0.3f, -UnityEngine.Random.Range(horizontalTransferDistanceMeters, new_base_size / 4)), Quaternion.identity);
                        objSetupRamp.transform.parent = granite_gameObject.transform;
                        objSetupRamp.transform.localScale = DesiredSize;
                        objSetupRamp.transform.Rotate(0, 0, -mezzanineRampAngleDegrees, Space.World);
                        // bollards
                        GameObject woodencyl1 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        woodencyl1.name = "Course_Ramp_wooden_cylinder_" + level + "_" + row + "_1";
                        woodencyl1.transform.position = objSetupRamp.transform.position + new Vector3(-horizontalTransferDistanceMeters / 2 - 0.5f, 1.0f, 1.75f);
                        //woodencyl1.transform.localRotation = Quaternion.Euler(130.0f, -14.0f, 23.0f);
                        woodencyl1.transform.localScale = new Vector3(0.3f, 2.0f, 0.3f);
                        woodencyl1.transform.parent = granite_gameObject.transform;
                        woodencyl1.GetComponent<MeshRenderer>().material = m_Material_wood;
                        woodencyl1.isStatic = true;
                        GameObject woodencyl2 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        woodencyl2.name = "Course_Ramp_wooden_cylinder_" + level + "_" + row + "_2";
                        woodencyl2.transform.position = objSetupRamp.transform.position + new Vector3(-horizontalTransferDistanceMeters / 2 - 0.5f, 1.0f, -1.75f);
                        //woodencyl2.transform.localRotation = Quaternion.Euler(130.0f, -14.0f, 23.0f);
                        woodencyl2.transform.localScale = new Vector3(0.3f, 2.0f, 0.3f);
                        woodencyl2.transform.parent = granite_gameObject.transform;
                        woodencyl2.GetComponent<MeshRenderer>().material = m_Material_wood;
                        woodencyl2.isStatic = true;

                        // draw egyptian only in the first ramp
                        if (DrawEgyptians && Egyptian_body && i == 0)
                        {
                            GameObject workers_gameObject = new GameObject();
                            workers_gameObject.name = "Team_Granite_" + level;
                            workers_gameObject.transform.parent = granite_gameObject.transform;
                            workers_gameObject.isStatic = true;
                            if (Sequenced)
                                workers_gameObject = objParent;

                            // draw capstan Operators
                            if (useCapstan)
                            for (int j = 0; j < capstanOperators / 6; j++)
                            {
                                // left hand
                                GameObject Egyptian = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                Egyptian.name = "Egyptian_granite_left_" + level + "_" + row + "_" + i + "_" + j + "_1";
                                Egyptian.transform.position = woodencyl1.transform.position + new Vector3(-0.5f, 0, 1.75f + j * 1.0f);
                                Egyptian.transform.parent = workers_gameObject.transform;
                                Egyptian.isStatic = true;
                                // right hand
                                GameObject Egyptian2 = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                Egyptian2.name = "Egyptian_granite_right_" + level + "_" + row + "_" + i + "_" + j + "_2";
                                Egyptian2.transform.position = woodencyl1.transform.position + new Vector3(-1.5f, 0, 1.75f + j * 1.0f);
                                Egyptian2.transform.parent = workers_gameObject.transform;
                                Egyptian2.isStatic = true;
                                // right hand 2
                                GameObject Egyptian6 = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                Egyptian6.name = "Egyptian_granite_right_" + level + "_" + row + "_" + i + "_" + j + "_3";
                                Egyptian6.transform.position = woodencyl1.transform.position + new Vector3(-2.5f, 0, 1.75f + j * 1.0f);
                                Egyptian6.transform.parent = workers_gameObject.transform;
                                Egyptian6.isStatic = true;

                                // left hand
                                GameObject Egyptian3 = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                Egyptian3.name = "Egyptian_granite_left_" + level + "_" + row + "_" + i + "_" + j + "_3";
                                Egyptian3.transform.position = woodencyl2.transform.position + new Vector3(-0.5f, 0, -(1.75f + j * 1.0f));
                                Egyptian3.transform.localRotation = Quaternion.Euler(0.0f, 180f, 0.0f);
                                Egyptian3.transform.parent = workers_gameObject.transform;
                                Egyptian3.isStatic = true;
                                // right hand
                                GameObject Egyptian4 = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                Egyptian4.name = "Egyptian_granite_right_" + level + "_" + row + "_" + i + "_" + j + "_4";
                                Egyptian4.transform.position = woodencyl2.transform.position + new Vector3(-1.5f, 0, -(1.75f + j * 1.0f));
                                Egyptian4.transform.localRotation = Quaternion.Euler(0.0f, 180f, 0.0f);
                                Egyptian4.transform.parent = workers_gameObject.transform;
                                Egyptian4.isStatic = true;
                                // right hand 2
                                GameObject Egyptian5 = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                Egyptian5.name = "Egyptian_granite_right_" + level + "_" + row + "_" + i + "_" + j + "_5";
                                Egyptian5.transform.position = woodencyl2.transform.position + new Vector3(-2.5f, 0, -(1.75f + j * 1.0f));
                                Egyptian5.transform.localRotation = Quaternion.Euler(0.0f, 180f, 0.0f);
                                Egyptian5.transform.parent = workers_gameObject.transform;
                                Egyptian5.isStatic = true;
                            }

                            // draw Pullers
                            int numPullersXRope = totalPullers / NumberOfRopesGroups;
                            for (int j = 0; j < NumberOfRopesGroups; j++)
                            {
                                for (int k = 0; k < numPullersXRope; k++)
                                {
                                    GameObject Egyptian = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                                    Egyptian.name = "Egyptian_granite_puller_" + level + "_" + row + "_" + i + "_" + j + "_" + k;
                                    Egyptian.transform.position = (woodencyl1.transform.position + woodencyl2.transform.position) / 2 + new Vector3(- 5.0f - k * 1.0f, 0, (-NumberOfRopesGroups / 2 + j)*1.5f);
                                    Egyptian.transform.localRotation = Quaternion.Euler(0, 270f, 0.0f);
                                    Egyptian.transform.parent = workers_gameObject.transform;
                                    Egyptian.isStatic = true;
                                }
                            }
                        }
                    }
                }
            }

            // Draw Half Course
            if (DrawHalfCourseForGraniteBlocks && DrawRow > 0)
            {
                currentCourseHeight = blockheight;
                // uses thickness from Khufu courses
                if ((selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) || (selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights))
                {
                    currentCourseHeight = GetBlockHeightForRow(DrawRow + 1);
                    bh2 = currentCourseHeight / 2;
                    bht2 = bh2 / pyramid_inclination_tg;
                    bhtl = Mathf.Sqrt(currentCourseHeight * currentCourseHeight + bht2 * bht2) + 0.3f;
                    setbackWide = currentCourseHeight / Mathf.Tan(degrees_to_radians(PyramidInclination));
                }

                GameObject row_gameObject = new GameObject();
                row_gameObject.name = "Course_Granite_" + level + "_" + (DrawRow + 1);
                row_gameObject.transform.parent = iter_gameObject.transform;
                row_gameObject.isStatic = isStatic;

                float sepi = sep * (DrawRow - row_ori + 1) / ch;
                int bxi = 0;
                float totalHeightUpToCurrentCourse = 0;
                float totalHeightUpToCurrentCourseTotal = 0;
                if ((selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) || (selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights))
                {
                    for (int hIndex = 0; hIndex < DrawRow - row_ori + 1; hIndex++)
                    {
                        totalHeightUpToCurrentCourse += GetBlockHeightForRow(row_ori + hIndex);
                    }
                    setbackKhufuCourseHeights += setbackWide;
                    sepi = setbackKhufuCourseHeights;
                }
                else
                    totalHeightUpToCurrentCourse = (DrawRow - row_ori + 1) * currentCourseHeight;

                last_h = totalHeightUpToCurrentCourse;
                last_v0 = v0;
                last_v1 = v1;
                numberOfBlocksX = 0;
                lastNumberOfBlockDrawnX = -1;
                x = -bs2 + sepi + bw2;
                v0 = new Vector3(bs2 - sepi, totalHeightUpToCurrentCourse, -(bs2 - sepi));              
                while (x < bs2 - sepi - bw2)
                {
                    lastCubeDrawn = null;
                    numberOfBlocksX++;
                    numberOfBlocksZ = 0;
                    lastNumberOfBlockDrawnZ = -1;
                    z = -bs2 + sepi + bw2;
                    lastobj = null;
                    while (z < bs2 - sepi - bw2)
                    {
                        numberOfBlocksZ++;
                        num_block_real++;
                        obj = null;
                        if (x < 0)
                        {
                            int rnd = UnityEngine.Random.Range(0, RockPrefab.Length);
                            obj = Instantiate(RockPrefab[rnd], objParent.transform.position + new Vector3(x, height + bh2 + totalHeightUpToCurrentCourse, z), Quaternion.identity);
                            obj.transform.localScale = new Vector3(blockwide - blockSeparation, currentCourseHeight, blockwide - blockSeparation);
                            obj.transform.name = "Block_" + row + "_" + numberOfBlocksX + "_" + numberOfBlocksZ;
                            obj.transform.parent = row_gameObject.transform;
                            obj.isStatic = isStatic || row == 0;
                            obj.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                            lastobj = obj;
                            lastNumberOfBlockDrawnZ = numberOfBlocksZ;
                            lastCubeDrawn = obj;
                            numberOfBlocksDrawn++;
                        }
                        z += blockwide;
                        numberOfBlocks++;
                        bxi++;
                        biter++;

                        if (maxBlocks > 0 && numberOfBlocks > maxBlocks) break;
                    }
                    // last block Z
                    if ((z != bs2 - sepi) && (x < 0))
                    {
                        // adapt block size
                        scaleChange = new Vector3(blockwide - blockSeparation, currentCourseHeight, blockwide - blockSeparation);
                        scaleChange.z = bs2 - sepi - (z - bw2);
                        z = z - (blockwide - scaleChange.z) / 2;
                        obj = Instantiate(RockPrefab[UnityEngine.Random.Range(0, RockPrefab.Length)], objParent.transform.position + new Vector3(x, height + bh2 + totalHeightUpToCurrentCourse, z), Quaternion.identity);
                        obj.transform.name = "Block_" + row + "_" + numberOfBlocksX + "_" + numberOfBlocksZ;
                        obj.transform.parent = row_gameObject.transform;
                        obj.transform.localScale = scaleChange;
                        obj.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;

                        if (lastobj)
                        {
                            GameObject objnew = Instantiate(RockPrefab[UnityEngine.Random.Range(0, RockPrefab.Length)],
                                        new Vector3(lastobj.transform.position.x,
                                                    lastobj.transform.position.y,
                                                    lastobj.transform.position.z + obj.transform.localScale.z / 2),
                                        Quaternion.identity);
                            objnew.transform.name = "BlockComb_Z_" + row + "_" + numberOfBlocksX + "_" + numberOfBlocksZ;
                            objnew.transform.localScale = new Vector3(lastobj.transform.localScale.x, lastobj.transform.localScale.y, lastobj.transform.localScale.z + obj.transform.localScale.z);
                            objnew.transform.parent = row_gameObject.transform;
                            if (DrawCasing)
                                objnew.GetComponent<MeshRenderer>().material = m_Material_Blank;
                            objnew.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                            // delete previous objects
                            Destroy(lastobj);
                            Destroy(obj);

                            lastobj = null;
                            obj = objnew;
                        }

                        obj.isStatic = isStatic || row == 0;
                        lastobj = obj;

                        numberOfBlocksDrawn++;
                        num_block_real++;
                    }
                    x += blockwide;
                    if (maxBlocks > 0 && numberOfBlocks > maxBlocks) break;
                }                
          
            }

        }

        force_old_length = forceblocksrow_total_total;
        force_old_horiz = forceblocksrow_horiz_total;
        force_old_vert = forceblocksrow_vert_total;

        // next level the initial ramp heights are zero
        if (real_level > -1)
        {
            HeightCornerInitialRamp = 0.0f;
            HeightCornerInitialRamp2 = 0.0f;
            HeightCornerInitialRamp3 = 0.0f;
            HeightCornerInitialRamp4 = 0.0f;
        }
        //Debug.Log("real_level:"+ real_level);
        //Debug.Log("HeightCornerInitialRamp:" + HeightCornerInitialRamp);
        //Debug.Log("HeightCornerInitialRamp2:" + HeightCornerInitialRamp2);
        //Debug.Log("HeightCornerInitialRamp3:" + HeightCornerInitialRamp3);
        //Debug.Log("HeightCornerInitialRamp4:" + HeightCornerInitialRamp4);

        //return length;
        if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Internal || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
            path_length += length_spiral;
        else
            path_length += length;

        // Include completed horizontal corner landings.
        if (feasibleTransport &&
            height + h > MinHeightSpiralRamp &&
            BelowFeasibleSpiralTop(height + h))
        {
            feasibleTransferDistance += feasibleSpiralWidth;
        }

        if (maxBlocks > 0 && numberOfBlocks > maxBlocks)
            yield break;
        else
            yield return StartCoroutine(compute_size_level(level + 1, new_base_size, path_wide, separation, height + h,
                                            old_length + length, biter, distblocks, forceblocks, force_old_length, force_old_vert, force_old_horiz, row,
                                            old_length_spiral + length_spiral, real_level + 1, nextRampWork, nextMaxAngle,
                                            blockant, distant, forceant, feasibleTransferDistance,
                                            ierLiftOrigin, dunhamEnd));
    }

    private void draw_one_size_level(int level, float base_size, float path_wide, float separation, float height, int index)
    {
        if (height > Height)
        {
            numberOfBlocksFinish = numberOfBlocks;
            return;
        }

        //float h = base_size * ramp_inclination_tg;  // height
        float h = base_size * ramp_inclination_tg * pyramid_inclination_tg / (ramp_inclination_tg + pyramid_inclination_tg);
        // divide by height of block
        int ch = Mathf.CeilToInt(h / blockheight);
        h = ch * blockheight; // adjust
        //float sep = h / pyramid_inclination_tg; // separation       
        float sep = base_size * ramp_inclination_tg / (ramp_inclination_tg + pyramid_inclination_tg);

        if (h < 0.524f)
        {
            numberOfBlocksFinish = numberOfBlocks;
            return;
        }

        float new_base_size = base_size - 2 * path_wide - 2 * separation - 2 * sep;  // new base size

        if (new_base_size < h / 2)
        {
            numberOfBlocksFinish = numberOfBlocks;
            return;
        }
       
        float bs2 = base_size / 2;

        // at start new row delete gameobjects in the midle
        if (numberOfBlocks == index)
        {
            for (int i = 0; i < blocksMidle2.Count; i++)
                GameObject.Destroy(blocksMidle2[i]);
            blocksMidle2.Clear();
            blocksMidle2 = new List<GameObject>(blocksMidle);
            blocksMidle.Clear();            
        }

        // Draw pyramid
        //Debug.Log("CH : "+ch);
        GameObject obj;
        Vector3 scaleChange;
        float nbs2 = new_base_size / 2;
        float bw2 = blockwide / 2;
        float bh2 = blockheight / 2;
        for (int i = 0; i < ch; i++)
        {
            float sepi = sep * i / ch;
            x = -bs2 + sepi + bw2;
            while (x < bs2 - sepi - bw2)
            {
                z = -bs2 + sepi + bw2;
                while (z < bs2 - sepi - bw2)
                {
                    if (numberOfBlocks==index)
                    {
                        obj = Instantiate(RockPrefab[UnityEngine.Random.Range(0, RockPrefab.Length)], objParent.transform.position + new Vector3(x, height + bh2 + i * blockheight, z), Quaternion.identity);
                        if (objParent)
                            obj.transform.parent = objParent.transform;
                        if (!((x < -bs2 + sepi + 2 * blockwide) || (x > bs2 - sepi - 2 * blockwide) || (z < -bs2 + sepi + 2 * blockwide) || (z > bs2 - sepi - 2 * blockwide)))
                            blocksMidle.Add(obj);
                        obj.isStatic = isStatic;
                        obj.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                        if (isRigidBody)
                        {
                            Rigidbody rb = obj.GetComponent<Rigidbody>();
                            if (rb)
                            {
                                rb.mass = massBlock;
                                rb.isKinematic = false;
                                rb.useGravity = true;
                            }
                        }
                        numberOfBlocksDrawn++;
                        return;
                    }
                    z += blockwide;
                    numberOfBlocks++;                    
                    if (maxBlocks > 0 && numberOfBlocks > maxBlocks) return;
                }
                // last block Z
                if (z != bs2 - sepi)
                {
                    if (numberOfBlocks == index)
                    {
                        // adapt block size
                        scaleChange = new Vector3(blockwide, blockheight, blockwide);
                        scaleChange.z = bs2 - sepi - (z - bw2);
                        z = z - (blockwide - scaleChange.z) / 2;
                        obj = Instantiate(RockPrefab[UnityEngine.Random.Range(0, RockPrefab.Length)], objParent.transform.position + new Vector3(x, height + bh2 + i * blockheight, z), Quaternion.identity);
                        if (objParent)
                            obj.transform.parent = objParent.transform;
                        obj.transform.localScale = scaleChange;
                        obj.isStatic = isStatic;
                        obj.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                        if (isRigidBody)
                        {
                            Rigidbody rb = obj.GetComponent<Rigidbody>();
                            if (rb)
                            {
                                rb.mass = massBlock * scaleChange.z / blockwide;
                                rb.isKinematic = false;
                                rb.useGravity = true;
                            }
                        }
                        if (!((x < -bs2 + sepi + 2 * blockwide) || (x > bs2 - sepi - 2 * blockwide) || (z < -bs2 + sepi + 2 * blockwide) || (z > bs2 - sepi - 2 * blockwide)))
                            blocksMidle.Add(obj);
                        numberOfBlocksDrawn++;
                        return;
                    }
                    numberOfBlocks++;                    
                    if (maxBlocks > 0 && numberOfBlocks > maxBlocks) return;
                }
                x += blockwide;
                if (maxBlocks > 0 && numberOfBlocks > maxBlocks) return;
            }
            // last block X
            if (x != bs2 - sepi)
            {
                // adapt block size
                scaleChange = new Vector3(blockwide, blockheight, blockwide);
                scaleChange.x = bs2 - sepi - (x - bw2);
                x = x - (blockwide - scaleChange.x) / 2;
                z = -bs2 + sepi + bw2;
                while (z < bs2 - sepi - bw2)
                {
                    if (numberOfBlocks == index)
                    {
                        obj = Instantiate(RockPrefab[UnityEngine.Random.Range(0, RockPrefab.Length)], objParent.transform.position + new Vector3(x, height + bh2 + i * blockheight, z), Quaternion.identity);
                        if (objParent)
                            obj.transform.parent = objParent.transform;
                        obj.transform.localScale = scaleChange;
                        obj.isStatic = isStatic;
                        obj.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                        if (isRigidBody)
                        {
                            Rigidbody rb = obj.GetComponent<Rigidbody>();
                            if (rb)
                            {
                                rb.mass = massBlock * scaleChange.x / blockwide;
                                rb.isKinematic = false;
                                rb.useGravity = true;
                            }
                        }
                        if (!((x < -bs2 + sepi + 2 * blockwide) || (x > bs2 - sepi - 2 * blockwide) || (z < -bs2 + sepi + 2 * blockwide) || (z > bs2 - sepi - 2 * blockwide)))
                            blocksMidle.Add(obj);
                        numberOfBlocksDrawn++;
                        return;
                    }
                    z += blockwide;
                    numberOfBlocks++;                    
                    if (maxBlocks > 0 && numberOfBlocks > maxBlocks) return;
                }
                // last block Z
                if (z != bs2 - sepi)
                {
                    // adapt block size
                    if (numberOfBlocks == index)
                    {
                        scaleChange.z = bs2 - sepi - (z - bw2);
                        z = z - (blockwide - scaleChange.z) / 2;
                        /*if (i == 0)
                            obj = Instantiate(RockDivPrefab, objParent.transform.position +new Vector3(x, height + bh2 + i * blockheight, z), Quaternion.identity);
                        else*/
                        obj = Instantiate(RockPrefab[UnityEngine.Random.Range(0, RockPrefab.Length)], objParent.transform.position + new Vector3(x, height + bh2 + i * blockheight, z), Quaternion.identity);
                        if (objParent)
                            obj.transform.parent = objParent.transform;
                        obj.transform.localScale = scaleChange;
                        obj.isStatic = isStatic;
                        obj.GetComponent<MeshRenderer>().enabled = !isStatic || !useGPUInstancing;
                        if (isRigidBody)
                        {
                            Rigidbody rb = obj.GetComponent<Rigidbody>();
                            if (rb)
                            {
                                rb.mass = massBlock * scaleChange.z / blockwide;
                                rb.isKinematic = false;
                                rb.useGravity = true;
                            }
                        }
                        if (!((x < -bs2 + sepi + 2 * blockwide) || (x > bs2 - sepi - 2 * blockwide) || (z < -bs2 + sepi + 2 * blockwide) || (z > bs2 - sepi - 2 * blockwide)))
                            blocksMidle.Add(obj);
                        numberOfBlocksDrawn++;
                        return;
                    }
                    numberOfBlocks++;                    
                    if (maxBlocks > 0 && numberOfBlocks > maxBlocks) return;
                }
                x += blockwide;
                if (maxBlocks > 0 && numberOfBlocks > maxBlocks) return;
            }
            if (maxBlocks > 0 && numberOfBlocks > maxBlocks) return;            
        }
        lastLevelBlocks = numberOfBlocks;
        lastLevel = level;
        draw_one_size_level(level + 1, new_base_size, path_wide, separation, height + h, index);
        return;
    }

    // Store the mathematical geometry of each ZigZag segment.
    private readonly List<(
        Vector3 a,
        Vector3 b,
        double w,
        int first,
        int end)> zzRuns = new();

    // Integrate the union outside the stepped pyramid, one course at a time.
    private double[] ZigVolumes(bool includeSurfaces,
        out (double ramp, double turn, double early, double deck)[] build,
        out double[] moment, double dz = 0.10)
    {
        int count = zzRuns[zzRuns.Count - 1].end;

        var result = new double[count];

        // Store the first vertical moment of each physical course.
        moment = new double[count];

        // Store incremental construction volumes by course.
        build = new (double ramp, double turn,
            double early, double deck)[count];

        var cuts = new List<double>();

        var boxes = new List<(
         double x0, double x1,
         double z0, double z1, double h, int stage)>();

        var spans = new List<(
            double l, double r, double h,
            int stage, bool turn)>();

        var xs = new List<double>();

        double y = 0;
        double ramps = 0;
        double turns = 0;

        double offset = Math.Max(0, zigZagOffsetMetres);

        double width = Math.Max(holeWide, holeWide2)
                       * blockwide;

        // Use the physical wearing layer independently of mesh thickness.
        double skin = includeSurfaces
            ? 0
            : Math.Max(0.0, zigSurfaceThickness);

        for (int k = 0; k < count; k++)
        {
            double dy = GetBlockHeightForRow(k);

            // Match the stepped stone boundary at the course bottom.
            double edge = BaseSize * 0.5
                          - y / pyramid_inclination_tg;

            cuts.Clear();
            boxes.Clear();

            cuts.Add(-edge);
            cuts.Add(edge);

            // Recreate both arms of each landing using the ZZ6D setback.
            for (int j = 0; j < zzRuns.Count; j++)
            {
                var r = zzRuns[j];

                if (k >= r.end)
                    continue;

                cuts.Add(r.a.z);
                cuts.Add(r.b.z);

                // Clip the fill below the landing surface in each course.
                if (k >= r.first)
                    continue;

                double fillHeight = includeSurfaces ? dy
                    : Math.Min(dy, r.a.y - skin - y);

                if (fillHeight <= 0)
                    continue;

                double axis = r.a.x;

                double inner = Math.Max(
                    0, axis - offset - zigZagLandingSize);

                double deck = GetBlockHeightForRow(r.first - 1);

                double outer = Math.Max(
                    axis + ZigLaneSpacing + width * 0.5,
                    axis - offset + deck / pyramid_inclination_tg
                    + width);

                // Reproduce the clearance above the previous landing.
                if (j >= 3 && k < r.first - 1)
                {
                    var prev = zzRuns[j - 2];

                    double limit = prev.a.x - offset
                        + GetBlockHeightForRow(prev.first - 1)
                        / pyramid_inclination_tg;

                    if (outer > limit)
                    {
                        outer += (limit - outer)
                            * Mathf.InverseLerp(
                                r.a.y - (float)deck,
                                prev.a.y + 4f,
                                (float)y);
                    }
                }

                // Stop when the stone course absorbs the support.
                if (outer - edge <= 0.001)
                    continue;

                double sign = r.a.z < 0 ? -1 : 1;

                // Register a rectangular landing section.
                void Box(double x0, double x1,
                         double z0, double z1)
                {
                    double a = sign * z0;
                    double b = sign * z1;

                    cuts.Add(a);
                    cuts.Add(b);

                    boxes.Add((
                        x0, x1,
                        Math.Min(a, b),
                        Math.Max(a, b), fillHeight, r.first - 1));
                }

                // Split the L-shaped support into two disjoint rectangles.
                Box(edge, outer, inner, outer);
                Box(inner, edge, edge, outer);
            }

            // Separate integration intervals at every geometric boundary.
            cuts.Sort();

            for (int c = 1; c < cuts.Count; c++)
            {
                double length = cuts[c] - cuts[c - 1];

                if (length <= 0)
                    continue;

                int n = (int)Math.Ceiling(length / dz);
                double step = length / n;

                for (int m = 0; m < n; m++)
                {
                    double z = cuts[c - 1] + (m + 0.5) * step;

                    spans.Clear();
                    xs.Clear();

                    // Clip each interval against the pyramid and course height.
                    void Add(double l, double u, double h,
                            bool landing, int stage)
                    {
                        if (Math.Abs(z) <= edge)
                            l = Math.Max(l, edge);

                        if (l >= u || h <= 0)
                            return;

                        h = Math.Min(h, dy);

                        // Never assign material before its physical course.
                        spans.Add((l, u, h, Math.Max(k, stage), landing));

                        xs.Add(l);
                        xs.Add(u);

                        double v = (u - l) * h * step;

                        if (landing)
                            turns += v;
                        else
                            ramps += v;
                    }

                    // Add the horizontal landing supports.
                    foreach (var b in boxes)
                    {
                        if (z >= b.z0 && z < b.z1)
                            Add(b.x0, b.x1, b.h, true, b.stage);
                    }

                    // Add the actual inclined ramp sections.
                    foreach (var r in zzRuns)
                    {
                        if (k >= r.end || r.b.z == r.a.z)
                            continue;

                        double f = (z - r.a.z)
                                   / (r.b.z - r.a.z);

                        if (f < 0 || f > 1)
                            continue;

                        double x = r.a.x
                                   + f * (r.b.x - r.a.x);

                        double top = r.a.y
                                     + f * (r.b.y - r.a.y)
                                     - skin;

                        // Assign the full column to the course reached by its surface.
                        int stage = r.first + Math.Min(
                            r.end - r.first - 1,
                            (int)Math.Floor(f * (r.end - r.first)));

                        Add(x - r.w, x + r.w, top - y, false, stage);
                    }

                    // Integrate the union instead of summing overlapping volumes.
                    xs.Sort();

                    // Process earlier structures first, with ramps before turns on ties.
                    if (includeSurfaces && spans.Count > 1)
                    {
                        spans.Sort((a, b) => a.stage != b.stage
                            ? a.stage.CompareTo(b.stage)
                            : a.turn.CompareTo(b.turn));
                    }

                    for (int p = 1; p < xs.Count; p++)
                    {
                        double l = xs[p - 1];
                        double u = xs[p];
                        double h = 0;

                        foreach (var s in spans)
                        {
                            if (s.l > l || s.r < u || s.h <= h)
                                continue;

                            if (includeSurfaces)
                            {
                                // Only charge the additional height above earlier work.
                                double added = (u - l) * (s.h - h) * step;

                                if (s.turn)
                                {
                                    // Preserve the original construction schedule.
                                    build[s.stage].turn += added;

                                    // Keep the entire top course at the turn deadline.
                                    if (k < s.stage)
                                        build[k].early += added;
                                    else
                                        build[k].deck += added;
                                }
                                else
                                    build[s.stage].ramp += added;
                            }

                            h = s.h;
                        }

                        // Integrate each net column at its physical centroid.
                        double dv = (u - l) * h * step;

                        result[k] += dv;

                        if (includeSurfaces)
                            moment[k] += dv * (y + 0.5 * h);
                    }
                }
            }

            y += dy;
        }

        // Report exterior volumes before and after overlap removal.
        double net = result.Sum();

        Debug.Log(
            $"ZZ6E surfaces={includeSurfaces} " +
            $"runs={zzRuns.Count} rows={count} " +
            $"ramps={ramps:F3} turns={turns:F3} " +
            $"overlap={ramps + turns - net:F3} " +
            $"net={net:F3} m3");

        return result;
    }

    private void ExportZigZagEmbankment(double[] fill, double[] total,
       (double ramp, double turn, double early, double deck)[] build,
        double[] moment)
    {
        try
        {
            string dir = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));

            string path = Path.Combine(
                dir, "pyramid_embankment_zigzag.csv");

            // Protect the original simulation logs.
            foreach (string file in new[]
            { txtname, csvrowname, csvitername, csvheadway, csvGraniteName })
            {
                if (!string.IsNullOrEmpty(file) &&
                    string.Equals(path,
                        Path.GetFullPath(Path.Combine(dir, file)),
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new IOException(
                        "ZigZag output conflicts with an existing log.");
                }
            }

            var lines = new List<string>
        {
            "Row;Lower (m);Upper (m);Fill (m3);Surface (m3);Exterior (m3);Cumulative (m3);Share (%);Cumulative (%);" +
            "Ramp added (m3);Turn added (m3);Built (m3);Built cumulative (m3);" +
            "Mean height (m);Physical mass (t);Cumulative mass (t);Gravity (MJ);Ramp friction (MJ);Turn friction (MJ);Work (MJ);Cumulative work (MJ)"
        };

            double volume = total.Sum();

            // Validate hauling data for every physical embankment course.
            bool timed = WorkingYearMinutes > 0 &&
                Enumerable.Range(0, total.Length)
                .All(i => zigRates.TryGetValue(i, out var rate)
                    && rate.payload > 0);

            // Accumulate both transport scenarios independently.
            double physF = 0;
            double physA = 0;
            double buildF = 0;
            double buildA = 0;

            // EMB14E: Track the revised construction schedule.
            double scheduled = 0;
            double earlySum = 0;

            double haulF = 0;
            double haulA = 0;

            double stopF = 0;
            double stopA = 0;

            double overlap = Mathf.Clamp01(embOverlap);            

            // EMB14F: Dismantling time relative to uphill fill transport.
            double removalFactor = Mathf.Clamp(
                embDismantlingPercent, 0f, 100f) / 100.0;

            if (timed)
            {
                lines[0] +=
                    ";Trips eq;Fixed headway (min);Adaptive headway (min)" +
                    ";Physical fixed (min);Physical adaptive (min)" +
                    ";Build fixed (min);Build adaptive (min)" +
                    ";Cumulative extra fixed (yr);Cumulative extra adaptive (yr)";
                // Append preparation, compaction and net stoppage statistics.
                lines[0] +=
                    ";Early support (m3);Scheduled (m3)" +
                    ";Prep (min);Comp (min)" +
                    ";Scheduled fixed (min);Scheduled adaptive (min)" +
                    ";Stop fixed (min);Stop adaptive (min)" +
                    ";Extra fixed (yr);Extra adaptive (yr)";
                // Append dismantling and total auxiliary transport costs.
                lines[0] +=
                    ";Removal fixed (min);Removal adaptive (min)" +
                    ";Cumulative removal fixed (min);Cumulative removal adaptive (min)" +
                    ";Auxiliary fixed (yr);Auxiliary adaptive (yr)";
            }
            else
            {
                Debug.LogWarning(
                    "EMB14D: Missing HEADWAY data. Check showInfoRow, payload and working year.");
            }

            double y = 0;
            double sum = 0, built = 0;

            // Convert physical volume into mass and mechanical work.
            double rho = embankmentDensity;
            double factor = rho * g / 1e6;

            // Match the horizontal transfer used by stone hauling.
            double turnPath = Math.PI * ZigLaneSpacing * 0.5
                + Mathf.Max(sledgeLength, blockwide);

            // Accumulate horizontal travel and mechanical work.
            double run = 0;
            double gravity = 0;
            double friction = 0;
            double turns = 0;

            int j = 0;

            // Validate the physical volume arrays.
            if (!(volume > 0) || fill.Length != total.Length)
                throw new InvalidDataException(
                    "Invalid ZigZag totals.");

            for (int k = 0; k < total.Length; k++)
            {
                // Use the actual course thickness.
                double top = y + GetBlockHeightForRow(k);

                // Separate structural fill from walking surfaces.
                double skin = total[k] - fill[k];

                if (!(fill[k] >= 0 && skin >= -1e-7 && top > y))
                    throw new InvalidDataException(
                        $"Invalid ZigZag course {k}.");

                // Accumulate the net exterior volume.
                sum += total[k];

                // Accumulate the material required at this construction stage.
                double added = build[k].ramp + build[k].turn;
                built += added;

                // Use the physical course, not the construction stage.
                if (k == zzRuns[j].end)
                    j++;

                var r = zzRuns[j];

                // Calculate the actual horizontal projection of this run.
                double dx = (double)r.b.x - r.a.x;
                double dz = (double)r.b.z - r.a.z;
                double rise = (double)r.b.y - r.a.y;

                if (rise <= 0 || k < r.first || k >= r.end)
                    throw new InvalidDataException(
                        $"Invalid ZigZag run at {k}.");

                // Horizontal travel per metre of vertical rise.
                double ratio = Math.Sqrt(dx * dx + dz * dz) / rise;

                // Physical volume and mean elevation.
                double v = total[k];
                double mean = v > 0 ? moment[k] / v : 0;

                // Gravitational work at the actual material elevation.
                double wg = factor * moment[k];

                // Friction along completed runs and the current partial rise.
                double wr = factor * frictionCoef *
                    (v * run + (moment[k] - y * v) * ratio);

                // Include only previously completed 180-degree turns.
                double wt = factor * frictionCoef * v * j * turnPath;

                // Advance to the upper boundary of the current course.
                run += (top - y) * ratio;

                // Accumulate mechanical work in MJ.
                gravity += wg;
                friction += wr;
                turns += wt;

                lines.Add(FormattableString.Invariant(
                    $"{k};{y:F3};{top:F3};{fill[k]:F6};{Math.Max(0, skin):F6};{total[k]:F6};{sum:F6};{100 * total[k] / volume:F6};{100 * sum / volume:F6};{build[k].ramp:F6};{build[k].turn:F6};{added:F6};{built:F6}"));

                y = top;

                // Append physical mass and auxiliary mechanical work.
                lines[k + 1] += FormattableString.Invariant(
                    $";{mean:F6};{v * rho / 1000:F6};{sum * rho / 1000:F6};{wg:F6};{wr:F6};{wt:F6};{wg + wr + wt:F6};{gravity + friction + turns:F6}");

                if (timed)
                {
                    var rate = zigRates[k];

                    // Use equivalent loads on the single ZigZag route.
                    double trips = added * rho / rate.payload;
                    double physicalTrips = v * rho / rate.payload;

                    // Reference scenario based on physical placement height.
                    double pf = physicalTrips * rate.fixedH;
                    double pa = physicalTrips * rate.adaptiveH;

                    // Construction scenario based on incremental material demand.
                    double bf = trips * rate.fixedH;
                    double ba = trips * rate.adaptiveH;

                    // Keep both scenarios independent.
                    physF += pf;
                    physA += pa;

                    buildF += bf;
                    buildA += ba;

                    // Append transport penalties and cumulative working years.
                    lines[k + 1] += FormattableString.Invariant(
                        $";{trips:F6};{rate.fixedH:F6};{rate.adaptiveH:F6};{pf:F6};{pa:F6};{bf:F6};{ba:F6};{buildF / WorkingYearMinutes:F8};{buildA / WorkingYearMinutes:F8}");

                    // EMB14E: Replace the original turn schedule only in this scenario.
                    double early = zigAdvanceSupports
                        ? build[k].early
                        : 0;

                    double due = zigAdvanceSupports
                        ? build[k].ramp + build[k].deck
                        : added;

                    double placed = due + early;

                    scheduled += placed;
                    earlySum += early;

                    // Calculate the actual preparation and compaction workload.
                    double prep = placed * Math.Max(0f, embPrepMinPerM3);
                    double comp = placed * Math.Max(0f, embCompMinPerM3);

                    // Recalculate hauling at the revised construction stage.
                    double loads = placed * rho / rate.payload;

                    double hf = loads * rate.fixedH;
                    double ha = loads * rate.adaptiveH;

                    haulF += hf;
                    haulA += ha;

                    // Use the next stone course as the available parallel work window.
                    zigRates.TryGetValue(k + 1, out var next);

                    double Stop(double haul, double window)
                    {
                        // Discount site work already performed during fill transport.
                        double left = prep + comp
                            - Math.Min(haul, (prep + comp) * overlap);

                        // Only unfinished lower support work may overlap stone hauling.
                        return placed > 0
                            ? left - Math.Min(window, left * early / placed)
                            : 0;
                    }

                    // Calculate independent fixed and adaptive stoppages.
                    double sf = Stop(hf, next.stoneF);
                    double sa = Stop(ha, next.stoneA);

                    stopF += sf;
                    stopA += sa;

                    // Export the revised schedule and cumulative additional time.
                    lines[k + 1] += FormattableString.Invariant(
                        $";{early:F6};{placed:F6};{prep:F6};{comp:F6};{hf:F6};{ha:F6};{sf:F6};{sa:F6};{(haulF + stopF) / WorkingYearMinutes:F8};{(haulA + stopA) / WorkingYearMinutes:F8}");

                    // EMB14F: Allocate removal costs to construction stages.
                    double removedF = haulF * removalFactor;
                    double removedA = haulA * removalFactor;

                    // Include hauling, net stoppages and dismantling once.
                    double auxF = (haulF + stopF + removedF)
                        / WorkingYearMinutes;

                    double auxA = (haulA + stopA + removedA)
                        / WorkingYearMinutes;

                    // Export individual and cumulative dismantling times.
                    lines[k + 1] += FormattableString.Invariant(
                        $";{hf * removalFactor:F6};{ha * removalFactor:F6};{removedF:F6};{removedA:F6};{auxF:F8};{auxA:F8}");
                }
            }

            // Verify that both distributions preserve the same net volume.
            if (Math.Abs(built - volume) > 1e-6)
                throw new InvalidDataException(
                    "ZigZag construction volume mismatch.");

            // Verify that advancing supports preserves the total volume.
            if (timed && Math.Abs(scheduled - volume) > 1e-6)
                throw new InvalidDataException(
                    "EMB14E volume mismatch.");

            File.WriteAllLines(path, lines);

            if (timed)
            {
                // Include all stone courses, including the auxiliary lift.
                double yearsF =
                    (zigRates.Values.Sum(x => x.stoneF) + buildF)
                    / WorkingYearMinutes;

                double yearsA =
                    (zigRates.Values.Sum(x => x.stoneA) + buildA)
                    / WorkingYearMinutes;

                Debug.Log(
                    $"EMB14D physical={physF:F2}/{physA:F2} min " +
                    $"build={buildF:F2}/{buildA:F2} min " +
                    $"total={yearsF:F6}/{yearsA:F6} yr");

                // Replace EMB14D transport rather than adding it twice.
                double finalF = yearsF
                    + (haulF - buildF + stopF) / WorkingYearMinutes;

                double finalA = yearsA
                    + (haulA - buildA + stopA) / WorkingYearMinutes;

                Debug.Log(
                    $"EMB14E early={earlySum:F3} m3 " +
                    $"stop={stopF:F2}/{stopA:F2} min " +
                    $"total={finalF:F6}/{finalA:F6} yr");

                // Add dismantling once after all stone courses are complete.
                double removalF = haulF * removalFactor;
                double removalA = haulA * removalFactor;

                double totalF = finalF + removalF / WorkingYearMinutes;
                double totalA = finalA + removalA / WorkingYearMinutes;

                Debug.Log(
                    $"EMB14F removal={removalF:F2}/{removalA:F2} min " +
                    $"total={totalF:F6}/{totalA:F6} yr");
            }

            // Report auxiliary mass and mechanical work.
            Debug.Log($"EMB14C mass={sum * rho / 1000:F3} t " +
                      $"gravity={gravity:F3} " +
                      $"ramp={friction:F3} " +
                      $"turns={turns:F3} " +
                      $"work={gravity + friction + turns:F3} MJ");

            Debug.Log($"EMB14B ramps={build.Sum(b => b.ramp):F3} " +
                      $"turns={build.Sum(b => b.turn):F3} " +
                      $"built={built:F3} m3");

            Debug.Log($"EMB14A rows={total.Length} " +
                      $"height={y:F3} net={sum:F3} m3 file={path}");
        }
        catch (Exception ex)
        {
            Debug.LogError($"EMB14A: {ex.Message}");
        }
    }

    // Store the previous landing elevation and inner edge on each side.
    private readonly Vector2[] zigPrevious = new Vector2[2];

    // Build vertical walls under the actual trimmed ZigZag floor.
    private void DrawZigFill(
        Transform parent, int level, int face, bool reverse,
        Vector3 a, Vector3 b, float height,
        float width, float thickness, int endRow)
    {
        // Match the alternating ramp direction.
        if (reverse)
        {
            a.z = -a.z;
            b.z = -b.z;
        }

        // Start the embankment below the floor.
        a.y += height - thickness;
        b.y += height - thickness;

        Vector3 w = Vector3.right * (width * 0.5f);

        var rim = new[]
        {
        a - w, a + w,
        b + w, b - w
    };

        // Preserve outward-facing triangle normals.
        if (a.z > b.z)
            Array.Reverse(rim);

        var vertices = new List<Vector3>();
        var triangles = new List<int>();

        // Build one exposed vertical wall section.
        void Wall(Vector3 p, Vector3 q, float bottom)
        {
            if (p.y <= bottom && q.y <= bottom)
                return;

            if (p.y < bottom)
                p = Vector3.Lerp(p, q,
                    (bottom - p.y) / (q.y - p.y));

            if (q.y < bottom)
                q = Vector3.Lerp(q, p,
                    (bottom - q.y) / (p.y - q.y));

            int n = vertices.Count;

            vertices.Add(p);
            vertices.Add(q);
            vertices.Add(new Vector3(q.x, bottom, q.z));
            vertices.Add(new Vector3(p.x, bottom, p.z));

            if (q.y > bottom)
                triangles.AddRange(new[] { n, n + 1, n + 2 });

            if (p.y > bottom)
                triangles.AddRange(new[] { n, n + 2, n + 3 });
        }

        // Intersect each floor edge with the successive stone courses.
        for (int j = 0; j < 4; j++)
        {
            Vector3 p = rim[j];
            Vector3 q = rim[(j + 1) % 4];

            float y = 0f;

            for (int k = 0;
                 k < endRow && y < Mathf.Max(p.y, q.y);
                 k++)
            {
                float edge = BaseSize * 0.5f
                             - y / pyramid_inclination_tg;

                float lo = 0f;
                float hi = 1f;

                // Clip the edge against one side of the pyramid.
                void Clip(float u, float v)
                {
                    if (u > edge && v > edge)
                    {
                        lo = 2f;
                        return;
                    }

                    if (u > edge)
                        lo = Mathf.Max(lo, (edge - u) / (v - u));

                    if (v > edge)
                        hi = Mathf.Min(hi, (edge - u) / (v - u));
                }

                // Test all four sides of the stone course.
                Clip(p.x, q.x);
                Clip(-p.x, -q.x);
                Clip(p.z, q.z);
                Clip(-p.z, -q.z);

                if (lo >= hi)
                {
                    Wall(p, q, y);
                    break;
                }

                Vector3 left = Vector3.Lerp(p, q, lo);
                Vector3 right = Vector3.Lerp(p, q, hi);

                if (lo > 0f)
                    Wall(p, left, y);

                if (hi < 1f)
                    Wall(right, q, y);

                p = left;
                q = right;

                y += GetBlockHeightForRow(k);
            }
        }

        if (triangles.Count == 0)
            return;

        // Create a single graphical mesh for the entire ramp support.
        var mesh = new Mesh();

        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);

        mesh.SetUVs(0, vertices.ConvertAll(
            v => new Vector2(v.x + v.z, v.y)));

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var fill = new GameObject($"ZigZag_fill_{level}");

        fill.transform.SetPositionAndRotation(
            objParent.transform.position,
            Quaternion.Euler(0f, face * 90f, 0f));

        fill.transform.SetParent(parent, true);

        fill.AddComponent<MeshFilter>().sharedMesh = mesh;

        fill.AddComponent<MeshRenderer>().sharedMaterial =
            m_Material_adobe ? m_Material_adobe : m_Material;

        fill.isStatic = true;
    }

    // Align the spiral floor with the actual transport segment.
    private void AlignSpiralFloor(GameObject floor, int face,
        float baseSize, float height, float segmentHeight,
        float segmentLength, float setback, float fraction,
        bool reverseZ = false, bool aboveSurface = false,
        Vector3? zigFrom = null, Vector3? zigTo = null)
    {
        float halfBase = baseSize * 0.5f;

        Vector3 start = new Vector3(halfBase, 0f, halfBase);

        Vector3 end = new Vector3(
            halfBase - setback * fraction,
            segmentHeight,
            halfBase - (baseSize - setback) * fraction);

        // Override the default geometry with the trimmed ZigZag endpoints.
        start = zigFrom ?? start;
        end = zigTo ?? end;

        // Reverse the travel direction on alternate ZigZag segments.
        if (reverseZ)
        {
            start.z = -start.z;
            end.z = -end.z;
        }

        Quaternion turn = Quaternion.Euler(0f, face * 90f, 0f);

        Vector3 direction = end - start;
        Vector3 centre = (start + end) * 0.5f;

        float yaw = Mathf.Atan2(-direction.z, direction.x)
            * Mathf.Rad2Deg;

        float slope = Mathf.Atan2(direction.y,
            new Vector2(direction.x, direction.z).magnitude)
            * Mathf.Rad2Deg;

        Quaternion rotation = turn * Quaternion.Euler(0f, yaw, slope);

        Vector3 scale = floor.transform.localScale;
        scale.x = segmentLength;

        floor.transform.localScale = scale;
        floor.transform.rotation = rotation;

        floor.transform.position = objParent.transform.position
            + Vector3.up * height
            + turn * centre
            + rotation * Vector3.up * (scale.y * (aboveSurface ? 0.5f : -0.5f));

        // Make both floor ends flush with the horizontal landing edges.
        if (zigFrom.HasValue && !aboveSurface && zigZagLandingSize > 0f)
        {
            Mesh mesh = floor.GetComponent<MeshFilter>().mesh;
            Vector3[] vertices = mesh.vertices;

            for (int j = 0; j < vertices.Length; j++)
            {
                Vector3 p = vertices[j];

                // Select the lower or upper end of the ramp.
                Vector3 point = p.x < 0f ? start : end;

                // Keep the cross-section parallel to the landing edge.
                point.x -= Mathf.Sign(direction.z) * p.z * scale.z;

                // Preserve the vertical floor thickness.
                point.y += (p.y - 0.5f) * scale.y;

                vertices[j] = floor.transform.InverseTransformPoint(
                    objParent.transform.position
                    + Vector3.up * height
                    + turn * point);
            }

            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();

            // Match the physical collider to the modified floor mesh.
            floor.GetComponent<BoxCollider>().enabled = false;
            floor.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }

    // Return the active spiral face using the selected starting face.
    private int GetSpiralFace(int level)
    {
        int offset = SingleRampFaceStart switch
        {
            RampPositionFace.NorthFace => 3,
            RampPositionFace.EastFace => 0,
            RampPositionFace.SouthFace => 1,
            RampPositionFace.WestFace => 2,
            _ => 0
        };

        return (level + offset) % 4;
    }

    private void DrawRamps(int level, float base_size, float height, float h, float sep, float length,
                            int row, float last_sepi, float last_length, float last_h,
                            Vector3 last_v0, Vector3 last_v1, float? ierFloorAngle = null,
                            int zigStartRow = 0,
                            Vector3? zigFrom = null, Vector3? zigTo = null)
    {
        // Skip only Spurred segments entirely below the spiral entrance.
        if (rampMethod == RampMethodType.Spurred &&
            height + h <= MinHeightSpiralRamp)
            return;

        // LH5: Reserve the first iteration for the straight approach.
        if (rampMethod == RampMethodType.Lehner &&
            (optionRamp == 1 ? level == 0 : MinHeightSpiralRamp > height))
            return;

        float bh2 = blockheight / 2;
        if (DrawUntilRow && row > DrawRow && rampMethod == RampMethodType.Integrated)
        {
            if (level % 4 == 1)
            {
                last_v0 = Quaternion.Euler(0, 90f, 0) * last_v0;
                last_v1 = Quaternion.Euler(0, 90f, 0) * last_v1;
            }
            else
            if (level % 4 == 2)
            {
                last_v0 = Quaternion.Euler(0, 180f, 0) * last_v0;
                last_v1 = Quaternion.Euler(0, 180f, 0) * last_v1;
            }
            else
            if (level % 4 == 3)
            {
                last_v0 = Quaternion.Euler(0, 270f, 0) * last_v0;
                last_v1 = Quaternion.Euler(0, 270f, 0) * last_v1;
            }
        }

        Transform foundTransform = objParent.transform.Find("Iter_" + level);
        GameObject iter_gameObject = null;
        if (foundTransform != null)
            iter_gameObject = foundTransform.gameObject;       
        if (iter_gameObject == null)
            iter_gameObject = objParent;
        GameObject ramp_gameObject = new GameObject();
        ramp_gameObject.name = "GroupRamp_" + level;
        ramp_gameObject.transform.parent = iter_gameObject.transform;
        ramp_gameObject.isStatic = true;
        if (Sequenced)
            ramp_gameObject = objParent;

        // height Change Ramp Conf
        var holeHeight = this.holeHeight;
        var holeWide = this.holeWide;
        if (height>heightChangeRampConf)
        {
            holeHeight = this.holeHeight2;
            holeWide = this.holeWide2;
        }

        // ramp        
        //float a1 = Mathf.Atan(sep / (base_size - sep));
        //float a2 = Mathf.Atan((h - HeightCornerInitialRamp) / (base_size - sep));
        float a1 = Mathf.Atan(sep / (base_size - sep));
        float a2 = Mathf.Atan((h - HeightCornerInitialRamp) / (base_size - sep));

        if (!directionRampsClockwise)
        {
            a2 = Mathf.Atan((h - HeightCornerInitialRamp4) / (base_size - sep));
            if (level<0)
               level = 4 - (Math.Abs(level) % 4);
        }

        // Align the IER removal volume and walls with the ramp floor.
        a2 = ierFloorAngle ?? a2;

        int zigzagStep = level;

        bool zigzagDirection = false;
        int faceIndex = 0;
        if (rampMethod == RampMethodType.ZigZag)
        {
            if (zigzagStep % 2 == 1) zigzagDirection = true; // Inverse direction for odd levels

            if (SingleRampFaceStart == RampPositionFace.NorthFace)
            {
                faceIndex = 2;
            }
            else if (SingleRampFaceStart == RampPositionFace.EastFace)
            {
                faceIndex = 3;
            }
            else if (SingleRampFaceStart == RampPositionFace.SouthFace)
            {
                faceIndex = 0;
            }
            else if (SingleRampFaceStart == RampPositionFace.WestFace)
            {
                faceIndex = 1;
            }
        }

        if (rampMethod == RampMethodType.Integrated || rampMethod == RampMethodType.ZigZag)
        {
            int activeFace = (rampMethod == RampMethodType.Integrated) ? (level % 4) : faceIndex;

            bool isZigZagInverted = (rampMethod == RampMethodType.ZigZag && (level % 2 != 0));
            float dirMultiplier = isZigZagInverted ? -1.0f : 1.0f;

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Ramp_" + level + "_" + row;

            float a1_deg = radians_to_degrees(a1);
            float a2_deg = radians_to_degrees(a2);

            if (activeFace == 0) // South Face
            {
                if (DrawUntilRow && row > DrawRow)
                    cube.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(-(holeWide - 2) * blockwide / 2, height + blockheight * holeHeight / 2, 0);
                else
                    cube.transform.position = objParent.transform.position + new Vector3((base_size - sep * dirMultiplier) / 2 - (holeWide - 2) * blockwide / 2, h / 2 + height + blockheight * holeHeight / 2, sep * dirMultiplier / 2);

                float rotY = isZigZagInverted ? (90 - a1_deg) : (90 + a1_deg);
                cube.transform.rotation = Quaternion.Euler(0, rotY, a2_deg * dirMultiplier);
            }
            else if (activeFace == 1) // West Face
            {
                if (DrawUntilRow && row > DrawRow)
                    cube.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(0, height + blockheight * holeHeight / 2, (holeWide - 2) * blockwide / 2);
                else
                    cube.transform.position = objParent.transform.position + new Vector3(sep * dirMultiplier / 2, h / 2 + height + blockheight * holeHeight / 2, -(base_size - sep * dirMultiplier) / 2 + (holeWide - 2) * blockwide / 2);

                float rotY = isZigZagInverted ? (-a1_deg) : a1_deg;
                cube.transform.rotation = Quaternion.Euler(0, rotY, -a2_deg * dirMultiplier);
            }
            else if (activeFace == 2) // North Face
            {
                if (DrawUntilRow && row > DrawRow)
                    cube.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3((holeWide - 2) * blockwide / 2, height + blockheight * holeHeight / 2, 0);
                else
                    cube.transform.position = objParent.transform.position + new Vector3(-(base_size - sep * dirMultiplier) / 2 + (holeWide - 2) * blockwide / 2, h / 2 + height + blockheight * holeHeight / 2, -sep * dirMultiplier / 2);

                float rotY = isZigZagInverted ? (90 - a1_deg) : (90 + a1_deg);
                cube.transform.rotation = Quaternion.Euler(0, rotY, -a2_deg * dirMultiplier);
            }
            else if (activeFace == 3) // East Face
            {
                if (DrawUntilRow && row > DrawRow)
                    cube.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(0, height + blockheight * holeHeight / 2, -(holeWide - 2) * blockwide / 2);
                else
                    // Intercambiamos el rol de sep para que el desplazamiento en las rampas pares/impares de la cara Este actúe en su eje correcto
                    cube.transform.position = objParent.transform.position + new Vector3(-sep * dirMultiplier / 2, h / 2 + height + blockheight * holeHeight / 2, (base_size - sep * dirMultiplier) / 2 - (holeWide - 2) * blockwide / 2);

                float rotY = isZigZagInverted ? (-a1_deg) : a1_deg;
                cube.transform.rotation = Quaternion.Euler(0, rotY, a2_deg * dirMultiplier);
            }

            // Apply face-aware dynamic positional shift vector when inverted, with correct axis mapping per face
            if (isZigZagInverted && rampMethod == RampMethodType.ZigZag)
            {
                float shiftMagnitude = length * Mathf.Sin(a1);
                float depthShift = length * (1.0f - Mathf.Cos(a1)) * 0.5f;

                Vector3 dynamicOffset = Vector3.zero;

                if (activeFace == 0) // South Face (X is span, Z is depth)
                    dynamicOffset = new Vector3(shiftMagnitude * 2.1f, 0f, depthShift * 1.5f);
                else if (activeFace == 1) // West Face (Z is span, X is depth -> axes swapped)
                    dynamicOffset = new Vector3(depthShift * 1.5f, 0f, shiftMagnitude * 2.1f);
                else if (activeFace == 2) // North Face (X is span, Z is depth)
                    dynamicOffset = new Vector3(-shiftMagnitude * 2.1f, 0f, -depthShift * 1.5f);
                else if (activeFace == 3) // East Face (Z is span, X is depth -> axes swapped)
                    dynamicOffset = new Vector3(-depthShift * 1.5f, 0f, -shiftMagnitude * 2.1f);

                cube.transform.position -= dynamicOffset / 2;
            }

            if (MethodInsideRamp)
            {
                if (level % 4 == 0)
                    cube.transform.position += Vector3.left * blockwide;
                else if (level % 4 == 1)
                    cube.transform.position += new Vector3(0, 0, blockwide);
                else if (level % 4 == 2)
                    cube.transform.position -= Vector3.left * blockwide;
                else if (level % 4 == 3)
                    cube.transform.position -= new Vector3(0, 0, blockwide);

                if (DrawUntilRow && row > DrawRow)
                    cube.transform.localScale = new Vector3(last_length * 2 - blockwide, blockheight * (holeHeight + 2), blockwide * (holeWide - 1));
                else
                    cube.transform.localScale = new Vector3(length - blockwide, blockheight * (holeHeight + 2), blockwide * (holeWide - 1));
            }
            else
            {
                if (DrawUntilRow && row > DrawRow)
                    cube.transform.localScale = new Vector3(last_length * 2, blockheight * holeHeight, blockwide * holeWide);
                else
                    cube.transform.localScale = new Vector3(length, blockheight * holeHeight, blockwide * holeWide);
            }

            // Handle initial ramp height offsets if applicable
            if (directionRampsClockwise && HeightCornerInitialRamp != 0.0f)
            {
                cube.transform.position += new Vector3(0, HeightCornerInitialRamp / 2, 0);
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cube.transform.position += new Vector3(0, 0, initialRampSetback);
                cube.transform.rotation = Quaternion.Euler(3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 3 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
            }
            if (!directionRampsClockwise && HeightCornerInitialRamp4 != 0.0f)
            {
                cube.transform.position += new Vector3(0, HeightCornerInitialRamp4 / 2, 0);
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp4 / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cube.transform.position += new Vector3(0, 0, initialRampSetback);
                cube.transform.rotation = Quaternion.Euler(3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 3 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
            }

            cube.transform.parent = ramp_gameObject.transform;

            // Align the ZigZag removal volume above the transport surface.
            if (rampMethod == RampMethodType.ZigZag && optionRamp == 1)
                AlignSpiralFloor(cube, activeFace, base_size, height, h, length,
                    sep, 1f, isZigZagInverted, true, zigFrom, zigTo);

            cube.isStatic = true;
            cube.AddComponent<DeleteObject>();
            cube.GetComponent<DeleteObject>().generatePyramid = this;
            cube.GetComponent<DeleteObject>().CommonGameObject = objParent;
            cube.GetComponent<DeleteObject>().deleteObject = !Decomisioning;
            cube.GetComponent<DeleteObject>().mainRamp = true;
            cube.GetComponent<MeshRenderer>().enabled = false;
            cube.GetComponent<BoxCollider>().isTrigger = true;
        }

        // ramp corner wide
        float base_size_ant = base_size;
        // not remove blocks in the first level
        if (level > 0 && (rampMethod == RampMethodType.Integrated || rampMethod == RampMethodType.Internal))
        {
            if (rampMethod == RampMethodType.Internal)
                 base_size += (blockwide + 1) * spiralRampSeparation;            
            GameObject cube_c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            // Match the internal corner opening to the turning platform.
            float holeDiag = rampMethod == RampMethodType.Internal && optionRamp == 1
                ? holeWide * blockwide * 2f
                : (holeWide + 1) * blockwide;
            cube_c.name = "Ramp-corner_" + level + "_" + row;
            if (level % 4 == 0)
                cube_c.transform.position = objParent.transform.position + new Vector3((base_size / 2) - holeDiag / 2, height + holeHeight * blockheight * 3 / 2, (base_size / 2) - holeDiag / 2);
            else
            if (level % 4 == 1)
                cube_c.transform.position = objParent.transform.position + new Vector3((base_size / 2) - holeDiag / 2, height + holeHeight * blockheight * 3 / 2, -(base_size / 2) + holeDiag / 2);
            else
            if (level % 4 == 2)
                cube_c.transform.position = objParent.transform.position + new Vector3(-(base_size / 2) + holeDiag / 2, height + holeHeight * blockheight * 3 / 2, -(base_size / 2) + holeDiag / 2);
            else
            if (level % 4 == 3)
                cube_c.transform.position = objParent.transform.position + new Vector3(-(base_size / 2) + holeDiag / 2, height + holeHeight * blockheight * 3 / 2, (base_size / 2) - holeDiag / 2);
            cube_c.transform.localScale = new Vector3(holeDiag, holeHeight * blockheight * 3, holeDiag);
            if (rampMethod == RampMethodType.ZigZag && zigzagDirection)
            {
                cube_c.transform.Rotate(0, 180f, 0, Space.World);
            }
            //cube_c.transform.parent = objParent.transform;
            cube_c.transform.parent = ramp_gameObject.transform;
            cube_c.isStatic = true;
            cube_c.AddComponent<DeleteObject>();
            cube_c.GetComponent<DeleteObject>().generatePyramid = this;
            cube_c.GetComponent<DeleteObject>().CommonGameObject = objParent;
            cube_c.GetComponent<DeleteObject>().deleteObject = !Decomisioning;            
            cube_c.GetComponent<MeshRenderer>().enabled = false;
            cube_c.GetComponent<BoxCollider>().isTrigger = true;
        }
        base_size = base_size_ant;

        // ramp floor
        if (DrawFloor)
        {
            int activeFace = (rampMethod != RampMethodType.ZigZag) ? (level % 4) : faceIndex;

            // Match the rendered spiral face to the transport entry point.
            if (rampMethod == RampMethodType.Spiral && optionRamp == 1
                && !Method2Ramp)
                activeFace = GetSpiralFace(level);

            bool isZigZagInverted = (rampMethod == RampMethodType.ZigZag && (level % 2 != 0));
            float dirMultiplier = isZigZagInverted ? -1.0f : 1.0f;

            GameObject cubefloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubefloor.name = "Ramp_floor_" + level + "_" + row;
            cubefloor.tag = "Ramp";

            float a1_deg = radians_to_degrees(a1);
            // Match the floor inclination to the transport geometry.
            float a2_deg = radians_to_degrees(ierFloorAngle ?? a2);

            if (activeFace == 0) // South Face floor
            {
                if (DrawUntilRow && row > DrawRow && rampMethod == RampMethodType.Integrated)
                    cubefloor.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(-(holeWide - 2) * blockwide / 2, height - bh2, 0);
                else
                    cubefloor.transform.position = objParent.transform.position + new Vector3((base_size - sep * dirMultiplier) / 2 - (holeWide - 2) * blockwide / 2, h / 2 + height - bh2, sep * dirMultiplier / 2);

                cubefloor.transform.position -= new Vector3(0.7f, 0, 0);
                if (setback)
                    cubefloor.transform.position += new Vector3(setbackWide / 2, 0, 0);
                if (MethodInsideRamp)
                    cubefloor.transform.position -= new Vector3(blockwide, 0, 0);

                float rotY = isZigZagInverted ? (90 - a1_deg) : (90 + a1_deg);
                cubefloor.transform.rotation = Quaternion.Euler(0, rotY, a2_deg * dirMultiplier);
            }
            else if (activeFace == 1) // West Face floor
            {
                if (DrawUntilRow && row > DrawRow && rampMethod == RampMethodType.Integrated)
                    cubefloor.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(0, height - bh2, (holeWide - 2) * blockwide / 2);
                else
                    cubefloor.transform.position = objParent.transform.position + new Vector3(sep * dirMultiplier / 2, h / 2 + height - bh2, -(base_size - sep * dirMultiplier) / 2 + (holeWide - 2) * blockwide / 2);

                cubefloor.transform.position -= new Vector3(0, 0, -0.7f);
                if (setback)
                    cubefloor.transform.position += new Vector3(0, 0, -setbackWide / 2);
                if (MethodInsideRamp)
                    cubefloor.transform.position -= new Vector3(0, 0, -blockwide);

                float rotY = isZigZagInverted ? (-a1_deg) : a1_deg;
                cubefloor.transform.rotation = Quaternion.Euler(0, rotY, -a2_deg * dirMultiplier);
            }
            else if (activeFace == 2) // North Face floor
            {
                if (DrawUntilRow && row > DrawRow && rampMethod == RampMethodType.Integrated)
                    cubefloor.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3((holeWide - 2) * blockwide / 2, height - bh2, 0);
                else
                    cubefloor.transform.position = objParent.transform.position + new Vector3(-(base_size - sep * dirMultiplier) / 2 + (holeWide - 2) * blockwide / 2, h / 2 + height - bh2, -sep * dirMultiplier / 2);

                cubefloor.transform.position -= new Vector3(-0.7f, 0, 0);
                if (setback)
                    cubefloor.transform.position += new Vector3(-setbackWide / 2, 0, 0);
                if (MethodInsideRamp)
                    cubefloor.transform.position -= new Vector3(-blockwide, 0, 0);

                float rotY = isZigZagInverted ? (90 - a1_deg) : (90 + a1_deg);
                cubefloor.transform.rotation = Quaternion.Euler(0, rotY, -a2_deg * dirMultiplier);
            }
            else if (activeFace == 3) // East Face floor
            {
                if (DrawUntilRow && row > DrawRow && rampMethod == RampMethodType.Integrated)
                    cubefloor.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(0, height - bh2, -(holeWide - 2) * blockwide / 2);
                else
                    cubefloor.transform.position = objParent.transform.position + new Vector3(-sep * dirMultiplier / 2, h / 2 + height - bh2, (base_size - sep * dirMultiplier) / 2 - (holeWide - 2) * blockwide / 2);

                cubefloor.transform.position -= new Vector3(0, 0, 0.7f);
                if (setback)
                    cubefloor.transform.position += new Vector3(0, 0, setbackWide / 2);
                if (MethodInsideRamp)
                    cubefloor.transform.position -= new Vector3(0, 0, blockwide);

                float rotY = isZigZagInverted ? (-a1_deg) : a1_deg;
                cubefloor.transform.rotation = Quaternion.Euler(0, rotY, a2_deg * dirMultiplier);
            }

            // Apply face-aware dynamic positional shift vector when inverted (matching cube)
            if (isZigZagInverted)
            {
                float shiftMagnitude = length * Mathf.Sin(a1);
                float depthShift = length * (1.0f - Mathf.Cos(a1)) * 0.5f;

                Vector3 dynamicOffset = Vector3.zero;

                if (activeFace == 0) // South Face
                    dynamicOffset = new Vector3(shiftMagnitude * 2.1f, 0f, depthShift * 1.5f);
                else if (activeFace == 1) // West Face
                    dynamicOffset = new Vector3(depthShift * 1.5f, 0f, shiftMagnitude * 2.1f);
                else if (activeFace == 2) // North Face
                    dynamicOffset = new Vector3(-shiftMagnitude * 2.1f, 0f, -depthShift * 1.5f);
                else if (activeFace == 3) // East Face
                    dynamicOffset = new Vector3(-depthShift * 1.5f, 0f, -shiftMagnitude * 2.1f);

                cubefloor.transform.position -= dynamicOffset / 2;
            }

            if (DrawUntilRow && row > DrawRow && rampMethod == RampMethodType.Integrated)
            {
                if (setback)
                    cubefloor.transform.localScale = new Vector3(last_length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide + setbackWide);
                else
                    cubefloor.transform.localScale = new Vector3(last_length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide);
            }
            else
            {
                if (setback)
                    cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide + setbackWide);
                else
                    cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide);

                if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.ZigZag || rampMethod == RampMethodType.Lehner)
                    cubefloor.transform.localScale = new Vector3(length + (blockwide * spiralRampSeparation), bh2 + 0.4f, holeWide * blockwide);
                if (rampMethod == RampMethodType.Internal)
                    cubefloor.transform.localScale = new Vector3(length - (blockwide * spiralRampSeparation), bh2 + 0.4f, holeWide * blockwide);
            }

            // The external ZigZag length already includes the ramp offset.
            if (rampMethod == RampMethodType.ZigZag && optionRamp == 1)
                cubefloor.transform.localScale = new Vector3(
                    length, bh2 + 0.4f, holeWide * blockwide);

            // Initial ramp height adjustments if applicable
            if (directionRampsClockwise && HeightCornerInitialRamp != 0.0f)
            {
                cubefloor.transform.position += new Vector3(0, HeightCornerInitialRamp / 2, 0);
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cubefloor.transform.position += new Vector3(0, 0, initialRampSetback);
                cubefloor.transform.rotation = Quaternion.Euler(3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 3 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
            }
            if (!directionRampsClockwise && HeightCornerInitialRamp4 != 0.0f)
            {
                cubefloor.transform.position += new Vector3(0, HeightCornerInitialRamp4 / 2, 0);
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp4 / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cubefloor.transform.position += new Vector3(0, 0, initialRampSetback);
                cubefloor.transform.rotation = Quaternion.Euler(3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 3 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
            }

            cubefloor.transform.parent = ramp_gameObject.transform;
            // Align the ZigZag floor with the actual transport centreline.
            if (rampMethod == RampMethodType.ZigZag && optionRamp == 1)
                AlignSpiralFloor(cubefloor, activeFace, base_size, height, h, length,
                    sep, 1f, isZigZagInverted, false, zigFrom, zigTo);
            if ((rampMethod == RampMethodType.Spiral ||
                 rampMethod == RampMethodType.Lehner ||
                 rampMethod == RampMethodType.Internal) && optionRamp == 1)
                AlignSpiralFloor(cubefloor, activeFace, base_size, height,
                    spiralDrawHeight, spiralDrawLength,
                    spiralDrawSetback, spiralDrawFraction);
            cubefloor.GetComponent<MeshRenderer>().material = m_Material;
            if (m_Material_floor)
                cubefloor.GetComponent<MeshRenderer>().material = m_Material_floor;
            cubefloor.isStatic = true;

            // Use the dedicated ZigZag embankment geometry.
            bool zigFill = rampMethod == RampMethodType.ZigZag &&
                           optionRamp == 1 &&
                           zigZagLandingSize > 0f &&
                           zigFrom.HasValue &&
                           zigTo.HasValue;

            // Reset the previous landing geometry on regeneration.
            if (zigFill && zigStartRow == 0)
                Array.Clear(zigPrevious, 0, 2);

            // Create one horizontal landing at the start of each return run.
            if (rampMethod == RampMethodType.ZigZag && optionRamp == 1 &&
                height > 0f && zigZagLandingSize > 0f)
            {
                // Build the landing and its stepped support from the top down.
                if (rampMethod == RampMethodType.ZigZag && optionRamp == 1 &&
                    zigStartRow > 0 && zigZagLandingSize > 0f &&
                    pyramid_inclination_tg > 0f)
                {
                    float axis = base_size * 0.5f;
                    float edge = axis - Mathf.Max(0f, zigZagOffsetMetres);

                    // Define the inner limits of both landing arms.
                    float arm = Mathf.Min(zigZagLandingSize, edge);
                    float inner = edge - arm;

                    // Preserve enough width for both adjoining ramp sections.
                    float width = Mathf.Max(this.holeWide, this.holeWide2)
                                  * blockwide;

                    float outer = Mathf.Max(
                        axis + ZigLaneSpacing + width * 0.5f,
                        edge + GetBlockHeightForRow(zigStartRow - 1)
                        / pyramid_inclination_tg + width);

                    // Identify the previous landing on the same side.
                    int side = isZigZagInverted ? 1 : 0;

                    Vector2 lower = zigPrevious[side];

                    float dyDeck = GetBlockHeightForRow(zigStartRow - 1);

                    // Store the upper surface and the inner stone boundary.
                    zigPrevious[side] = new Vector2(
                        height, edge + dyDeck / pyramid_inclination_tg);

                    // Preserve the original landing dimensions.
                    float deckOuter = outer;

                    float signZ = isZigZagInverted ? -1f : 1f;

                    Quaternion turn = Quaternion.Euler(
                        0f, activeFace * 90f, 0f);

                    Material deck = m_Material_corner ? m_Material_corner
                        : cubefloor.GetComponent<MeshRenderer>().sharedMaterial;

                    float top = height;

                    // Build successive layers using the actual course heights.
                    for (int k = zigStartRow - 1; k >= 0; k--)
                    {
                        float dy = Mathf.Min(top, GetBlockHeightForRow(k));

                        if (dy <= 0f)
                            break;

                        // Follow the outside edge of the stone course below the turn.
                        edge += dy / pyramid_inclination_tg;

                        // Reserve four metres above the previous landing on this side.
                        if (k < zigStartRow - 1 &&
                            lower.x > 0f &&
                            deckOuter > lower.y)
                        {
                            // Gradually retract the upper support towards the pyramid.
                            float f = Mathf.InverseLerp(
                                height - dyDeck,
                                lower.x + 4f,
                                top - dy);

                            outer = Mathf.Lerp(deckOuter, lower.y, f);
                        }

                        float strip = outer - edge;

                        // Stop when the pyramid completely supports the landing.
                        if (strip <= 0.001f)
                            break;

                        bool isDeck = k == zigStartRow - 1;
                        float mid = (edge + outer) * 0.5f;

                        // Create one rectangular section of the current layer.
                        void AddPart(string suffix, float x, float z,
                            float sx, float sz)
                        {
                            GameObject part =
                                GameObject.CreatePrimitive(PrimitiveType.Cube);

                            part.name = isDeck
                                ? $"Ramp_corner_ZigZag_{level}_{zigStartRow}_{suffix}"
                                : $"ZigZag_support_{level}_{k}_{suffix}";

                            if (isDeck)
                                part.tag = "Ramp";
                            else
                                part.GetComponent<BoxCollider>().enabled = false;

                            Vector3 centre = new Vector3(
                                x, top - dy * 0.5f, signZ * z);

                            part.transform.localScale =
                                new Vector3(sx, dy, sz);

                            part.transform.SetPositionAndRotation(
                                objParent.transform.position + turn * centre,
                                turn);

                            part.transform.SetParent(
                                ramp_gameObject.transform, true);

                            part.GetComponent<MeshRenderer>().sharedMaterial =
                                isDeck ? deck
                                : (m_Material_adobe ? m_Material_adobe : m_Material);

                            part.isStatic = true;
                        }

                        // Split the L into two non-overlapping strips.
                        AddPart("Main",
                            mid, (inner + outer) * 0.5f,
                            strip, outer - inner);

                        AddPart("Side",
                            (inner + edge) * 0.5f, mid,
                            edge - inner, strip);

                        top -= dy;
                    }
                }
            }

            // Align the Feasible floor with the actual transport geometry.
            if (rampMethod == RampMethodType.Feasible && optionRamp == 1)
            {
                // Exclude segments outside Stephen's secondary ramp elevation range.
                if (height + h <= MinHeightSpiralRamp ||
                    !BelowFeasibleSpiralTop(height))
                {
                    cubefloor.SetActive(false);
                }
                else
                {
                    // Use Stephen's secondary ramp width in metres.
                    Vector3 feasibleFloorScale = cubefloor.transform.localScale;
                    feasibleFloorScale.z = feasibleSpiralWidth;
                    cubefloor.transform.localScale = feasibleFloorScale;

                    // Align the complete segment before trimming its lower end.
                    // Reserve the horizontal corner landing.
                    AlignSpiralFloor(cubefloor, activeFace,
                        base_size - feasibleSpiralWidth,
                        height, h, length, sep, 1f);

                    Quaternion feasibleTurn =
                        Quaternion.Euler(0f, activeFace * 90f, 0f);

                    cubefloor.transform.position +=
                        feasibleTurn * Vector3.right * (feasibleSpiralWidth * 0.5f);

                    // Preserve the upper endpoint and start exactly at the transfer height.
                    float startFraction = Mathf.Clamp01(
                        (MinHeightSpiralRamp - height) / h);

                    if (startFraction > 0f)
                    {
                        float cutLength = length * startFraction;

                        Vector3 scale = cubefloor.transform.localScale;
                        scale.x -= cutLength;
                        cubefloor.transform.localScale = scale;

                        cubefloor.transform.position +=
                            cubefloor.transform.right * (cutLength * 0.5f);
                    }

                    // Trim the upper end at Stephen's apex platform elevation.
                    float endFraction = Mathf.Clamp01(
                        (height + h - maxHeightFeasibleSpiralRamp) / h);

                    if (endFraction > 0f)
                    {
                        float upperCutLength = length * endFraction;

                        Vector3 scale = cubefloor.transform.localScale;
                        scale.x -= upperCutLength;
                        cubefloor.transform.localScale = scale;

                        cubefloor.transform.position -=
                            cubefloor.transform.right * (upperCutLength * 0.5f);
                    }

                    // Create a horizontal square landing at each completed turn.
                    if (BelowFeasibleSpiralTop(height + h))
                    {
                        float cornerOffset = base_size * 0.5f - sep;
                        float thickness = cubefloor.transform.localScale.y;

                        GameObject landing = Instantiate(
                            cubefloor, cubefloor.transform.parent);

                        landing.name = "Feasible_corner_" + level;

                        landing.transform.rotation = feasibleTurn;

                        landing.transform.localScale = new Vector3(
                            feasibleSpiralWidth, thickness, feasibleSpiralWidth);

                        landing.transform.position = objParent.transform.position
                            + feasibleTurn * new Vector3(
                                cornerOffset,
                                height + h - thickness * 0.5f,
                                -cornerOffset);

                        // Support the horizontal landing down to the pyramid corner.
                        float outerRadius = cornerOffset + feasibleSpiralWidth * 0.5f;

                        float supportBaseHeight = Mathf.Max(0f,
                            (BaseSize * 0.5f - outerRadius) * pyramid_inclination_tg);

                        float supportTopHeight = height + h - thickness;
                        float supportHeight = supportTopHeight - supportBaseHeight;

                        if (supportHeight > 0.001f)
                        {
                            GameObject support =
                                GameObject.CreatePrimitive(PrimitiveType.Cube);

                            support.name = "Feasible_corner_support_" + level;
                            support.transform.SetParent(landing.transform.parent, false);

                            support.transform.rotation = feasibleTurn;

                            support.transform.localScale = new Vector3(
                                feasibleSpiralWidth, supportHeight, feasibleSpiralWidth);

                            support.transform.position = objParent.transform.position
                                + feasibleTurn * new Vector3(
                                    cornerOffset,
                                    supportTopHeight - supportHeight * 0.5f,
                                    -cornerOffset);

                            if (m_Material_adobe)
                                support.GetComponent<MeshRenderer>().material = m_Material_adobe;
                            else if (m_Material)
                                support.GetComponent<MeshRenderer>().material = m_Material;

                            support.isStatic = true;

                            // Count only the volume outside the pyramid.
                            double cornerVolume = CalculateSpiralExteriorVolume(support);

                            feasibleCornerVolume += cornerVolume;
                            feasibleCornerCount++;

                            // The course counter has already advanced past the turn.
                            if (exportFeasibleEmbankment)
                                feasibleSupports.Add((
                                    row - 1,
                                    supportBaseHeight,
                                    supportTopHeight,
                                    cornerVolume));

                            Debug.Log($"Feasible corner support: {support.name}, " +
                                $"Height: {supportHeight:F3} m, " +
                                $"Exterior volume: {cornerVolume:N2} m³");
                        }
                    }
                }
            }
            else if ((rampMethod == RampMethodType.Feasible ||
                      rampMethod == RampMethodType.Spurred ||
                      (rampMethod == RampMethodType.Lehner && optionRamp != 1)) &&
                      MinHeightSpiralRamp > 0)
            {
                // Align the upper walking surface with the spiral entrance height.
                float minFloorHeight = MinHeightSpiralRamp;

                if (rampMethod == RampMethodType.Spurred)
                {
                    minFloorHeight += objParent.transform.position.y
                        - cubefloor.transform.localScale.y
                        * Mathf.Abs(cubefloor.transform.up.y);
                }

                AdjustToMinHeight(cubefloor, minFloorHeight);
            }

            // Match the ZigZag support to the actual trimmed floor.
            if (zigFill && cubefloor.activeSelf)
            {
                DrawZigFill(
                    ramp_gameObject.transform,
                    level,
                    activeFace,
                    isZigZagInverted,
                    zigFrom.Value,
                    zigTo.Value,
                    height,
                    cubefloor.transform.localScale.z,
                    cubefloor.transform.localScale.y,
                    row);
            }
            else if ((rampMethod == RampMethodType.Spiral ||
                      rampMethod == RampMethodType.Feasible ||
                      rampMethod == RampMethodType.Spurred ||
                      rampMethod == RampMethodType.ZigZag ||
                      rampMethod == RampMethodType.Lehner)
                      && cubefloor.activeSelf)
            {
                DrawSteppedEmbankment(
                    cubefloor, false, height, height + h);
            }
        }        

        if (DrawWall && rampMethod == RampMethodType.Integrated)
        {
            // ramp wall
            GameObject cubewall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubewall.name = "Ramp_wall_" + level + "_" + row;
            cubewall.tag = "Ramp";

            if (level % 4 == 0)
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(-(holeWide - 1) * blockwide, height + blockheight * holeHeight/2, 0);
                else
                    cubewall.transform.position = objParent.transform.position + new Vector3((base_size - sep) / 2 - (holeWide-1) * blockwide, h / 2 + height + blockheight * holeHeight/2, sep / 2);
                cubewall.transform.rotation = Quaternion.Euler(0, 90 + radians_to_degrees(a1), radians_to_degrees(a2));
            }
            else
            if (level % 4 == 1)
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(0, height + blockheight * holeHeight / 2, (holeWide - 1) * blockwide);
                else
                    cubewall.transform.position = objParent.transform.position + new Vector3(sep / 2, h / 2 + height + blockheight * holeHeight / 2, -(base_size - sep) / 2 + (holeWide - 1) * blockwide);
                cubewall.transform.rotation = Quaternion.Euler(0, radians_to_degrees(a1), -radians_to_degrees(a2));
            }
            else
            if (level % 4 == 2)
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3((holeWide - 1) * blockwide, height + blockheight * holeHeight / 2, 0);
                else
                    cubewall.transform.position = objParent.transform.position + new Vector3(-(base_size - sep) / 2 + (holeWide - 1) * blockwide, h / 2 + height + blockheight * holeHeight / 2, -sep / 2);
                cubewall.transform.rotation = Quaternion.Euler(0, 90 + radians_to_degrees(a1), -radians_to_degrees(a2));
            }
            else
            if (level % 4 == 3)
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(0, height + blockheight * holeHeight / 2, -(holeWide - 1) * blockwide);
                else
                    cubewall.transform.position = objParent.transform.position + new Vector3(-sep / 2, h / 2 + height + blockheight * holeHeight / 2, (base_size - sep) / 2 - (holeWide - 1) * blockwide);
                cubewall.transform.rotation = Quaternion.Euler(0, radians_to_degrees(a1), radians_to_degrees(a2));
            }
            if (MethodInsideRamp)
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.localScale = objParent.transform.position + new Vector3(last_length - (holeWide+2) * blockwide * 2, blockheight * (holeHeight+2), 0.1f);
                else
                    cubewall.transform.localScale = objParent.transform.position + new Vector3(length - (holeWide+2) * blockwide * 2, blockheight * (holeHeight+2), 0.1f);
            }
            else
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.localScale = new Vector3(last_length - (holeWide + 1) * blockwide * 2, blockheight * holeHeight , 0.1f);
                else
                    cubewall.transform.localScale = new Vector3(length - (holeWide + 1) * blockwide * 2, blockheight * holeHeight, 0.1f);
            }
            //cubewall.transform.parent = objParent.transform;
            cubewall.transform.parent = ramp_gameObject.transform;
            cubewall.GetComponent<MeshRenderer>().material = m_Material;
            cubewall.isStatic = true;
        }

        // corner floor
        base_size_ant = base_size;
        if (DrawFloor && (rampMethod == RampMethodType.Integrated || rampMethod == RampMethodType.Internal))
        {
            if (rampMethod == RampMethodType.Internal || rampMethod == RampMethodType.ZigZag)
                base_size += (blockwide + 1) * spiralRampSeparation;
            GameObject cubecorner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubecorner.name = "Ramp_corner_" + level + "_" + row;
            cubecorner.tag = "Ramp";
            float holeDiag = MathF.Sqrt((holeWide * blockwide) * (holeWide * blockwide));
            if (level % 4 == 0)
            {
                cubecorner.transform.position = objParent.transform.position + new Vector3((base_size / 2 - holeDiag), height, (base_size / 2 - holeDiag));
                if (setback)
                    cubecorner.transform.position += new Vector3(setbackWide, 0, setbackWide);
                cubecorner.transform.localRotation = Quaternion.Euler(100.0f, -27.0f, -32.0f);
            }
            else
            if (level % 4 == 1)
            {
                cubecorner.transform.position = objParent.transform.position + new Vector3((base_size / 2 - holeDiag), height, -(base_size / 2 - holeDiag));
                if (setback)
                    cubecorner.transform.position += new Vector3(setbackWide, 0, -setbackWide);
                cubecorner.transform.localRotation = Quaternion.Euler(100.0f, 53.0f, 48.0f);
            }
            else
            if (level % 4 == 2)
            {
                cubecorner.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - holeDiag), height, -(base_size / 2 - holeDiag));
                if (setback)
                    cubecorner.transform.position += new Vector3(-setbackWide, 0, -setbackWide);
                cubecorner.transform.localRotation = Quaternion.Euler(80.0f, -42.0f, -48.0f);
            }
            else
            if (level % 4 == 3)
            {
                cubecorner.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - holeDiag), height, (base_size / 2 - holeDiag));
                if (setback)
                    cubecorner.transform.position += new Vector3(-setbackWide, 0, setbackWide);
                cubecorner.transform.localRotation = Quaternion.Euler(80.0f, 32.0f, 27.0f);
            }
            if (setback)
                cubecorner.transform.localScale = new Vector3(holeWide * blockwide * 2 + setbackWide, holeWide * blockwide * 2 + setbackWide, 0.1f);
            else
                cubecorner.transform.localScale = new Vector3(holeWide * blockwide * 2, holeWide * blockwide * 2, 0.1f);
            //cubecorner.transform.parent = objParent.transform;
            // Keep the internal turning platform horizontal and flush with the ramp.
            if (rampMethod == RampMethodType.Internal && optionRamp == 1)
            {
                cubecorner.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                cubecorner.transform.position -= Vector3.up * 0.05f;
            }
            cubecorner.transform.parent = ramp_gameObject.transform;
            cubecorner.GetComponent<MeshRenderer>().material = m_Material_corner;
            cubecorner.isStatic = true;
        }
        base_size = base_size_ant;

        // corner wall
        if (DrawWall && rampMethod == RampMethodType.Integrated)
        {
            GameObject cubecorner_wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubecorner_wall.name = "Ramp_cornerwall_" + level + "_" + row;
            cubecorner_wall.tag = "Ramp";
            float holeDiag = MathF.Sqrt(((holeWide+1) * blockwide) * ((holeWide + 1) * blockwide));
            if (level % 4 == 0)
            {
                cubecorner_wall.transform.position = objParent.transform.position + new Vector3((base_size / 2) - holeDiag, height + blockheight * holeHeight/2, (base_size / 2) - holeDiag);
                cubecorner_wall.transform.localRotation = Quaternion.Euler(180.0f, 60.0f, 0.0f);
            }
            else
            if (level % 4 == 1)
            {
                cubecorner_wall.transform.position = objParent.transform.position + new Vector3((base_size / 2) - holeDiag, height + blockheight * holeHeight/2, -(base_size / 2) + holeDiag);
                cubecorner_wall.transform.localRotation = Quaternion.Euler(0.0f, -30.0f, 0.0f);
            }
            else
            if (level % 4 == 2)
            {
                cubecorner_wall.transform.position = objParent.transform.position + new Vector3(-(base_size / 2) + holeDiag, height + blockheight * holeHeight/2, -(base_size / 2) + holeDiag);
                cubecorner_wall.transform.localRotation = Quaternion.Euler(0.0f, 60.0f, 0.0f);
            }
            else
            if (level % 4 == 3)
            {
                cubecorner_wall.transform.position = objParent.transform.position + new Vector3(-(base_size / 2) + holeDiag, height + blockheight * holeHeight/2, (base_size / 2) - holeDiag);
                cubecorner_wall.transform.localRotation = Quaternion.Euler(180.0f, -30.0f, 0.0f);
            }
            cubecorner_wall.transform.localScale = new Vector3((holeWide + 1) * blockwide / 2, blockheight * holeHeight, 0.1f);
            //cubecorner_wall.transform.parent = objParent.transform;
            cubecorner_wall.transform.parent = ramp_gameObject.transform;
            cubecorner_wall.GetComponent<MeshRenderer>().material = m_Material_corner;
            cubecorner_wall.isStatic = true;
        }

        // wooden cylinder
        if (DrawWoodenCyl && !exportPyramidObj && rampMethod == RampMethodType.Integrated)
        {
            float angleInRadians = PyramidInclination * (MathF.PI / 180.0f);
            float baseWidth = (holeWide + 1.0f) * blockwide;
            float height_wood = baseWidth * MathF.Tan(angleInRadians);
            float hypotenuse_wood = baseWidth / MathF.Cos(angleInRadians) * 2 / 3;

            GameObject woodencyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            woodencyl.name = "Ramp_wooden_cylinder_" + level + "_" + row;
            if (level % 4 == 0)
            {
                woodencyl.transform.position = objParent.transform.position + new Vector3((base_size / 2) - (holeWide + 1) * blockwide / 2, height + hypotenuse_wood / 2, (base_size / 2) - (holeWide + 1) * blockwide / 2);
                woodencyl.transform.localRotation = Quaternion.Euler(-7.0f, -35.0f, 45.0f);

            }
            else
            if (level % 4 == 1)
            {
                woodencyl.transform.position = objParent.transform.position + new Vector3((base_size / 2) - (holeWide + 1) * blockwide / 2, height + hypotenuse_wood / 2, -(base_size / 2) + (holeWide + 1) * blockwide / 2);
                woodencyl.transform.localRotation = Quaternion.Euler(45.0f, -35.0f, 7.0f);

            }
            else
            if (level % 4 == 2)
            {
                woodencyl.transform.position = objParent.transform.position + new Vector3(-(base_size / 2) + (holeWide + 1) * blockwide / 2, height + hypotenuse_wood / 2, -(base_size / 2) + (holeWide + 1) * blockwide / 2);
                woodencyl.transform.localRotation = Quaternion.Euler(45.0f, 14.0f, -23.0f);

            }
            else
            if (level % 4 == 3)
            {
                woodencyl.transform.position = objParent.transform.position + new Vector3(-(base_size / 2) + (holeWide + 1) * blockwide / 2, height + hypotenuse_wood / 2, (base_size / 2) - (holeWide + 1) * blockwide / 2);
                woodencyl.transform.localRotation = Quaternion.Euler(130.0f, -14.0f, 23.0f);

            }
            woodencyl.transform.localScale = new Vector3(0.3f, hypotenuse_wood, 0.3f);
            //woodencyl.transform.parent = objParent.transform;
            woodencyl.transform.parent = ramp_gameObject.transform;
            woodencyl.GetComponent<MeshRenderer>().material = m_Material_wood;
            woodencyl.isStatic = true;
        }

        GameObject workers_gameObject = new GameObject();
        workers_gameObject.name = "Team_" + level;
        workers_gameObject.transform.parent = iter_gameObject.transform;
        workers_gameObject.isStatic = true;
        if (Sequenced)
            workers_gameObject = objParent;

        // stone sled
        if (DrawEgyptians && stone_sled && height<Height*0.9f && !exportPyramidObj && rampMethod == RampMethodType.Integrated)
        {
            GameObject stone_sled1 = Instantiate(stone_sled, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
            stone_sled1.name = "stone_sled_" + level + "_" + row;
            if (level % 4 == 0)
            {
                stone_sled1.transform.position = objParent.transform.position + new Vector3((base_size / 2 - holeWide * blockwide / 2), height + 1.5f, (base_size / 2 - 2.5f * blockwide));
                stone_sled1.transform.localRotation = Quaternion.Euler(0.0f, 90.0f+ RampInclination, RampInclination);
            }
            else
            if (level % 4 == 1)
            {
                stone_sled1.transform.position = objParent.transform.position + new Vector3((base_size / 2 - 2.5f * blockwide), height + 1.5f, -(base_size / 2 - holeWide * blockwide / 2));
                stone_sled1.transform.localRotation = Quaternion.Euler(0.0f, RampInclination, -RampInclination);
            }
            else
            if (level % 4 == 2)
            {
                stone_sled1.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - holeWide * blockwide / 2), height + 0.75f, -(base_size / 2 - 2.5f * blockwide));
                stone_sled1.transform.localRotation = Quaternion.Euler(0.0f, 90.0f+ RampInclination, -RampInclination);
            }
            else
            if (level % 4 == 3)
            {
                stone_sled1.transform.position = new Vector3(-(base_size / 2 - 2.5f * blockwide), height + 1.5f, (base_size / 2 - holeWide * blockwide / 2));
                stone_sled1.transform.localRotation = Quaternion.Euler(0.0f, RampInclination, RampInclination);
            }
            //stone_sled1.transform.parent = objParent.transform;
           stone_sled1.transform.parent = workers_gameObject.transform;
           stone_sled1.isStatic = true;
           stone_sled1.transform.position = stone_sled1.transform.position + new Vector3(0, -0.8f, 0);
        }

        // egyptians
        if (DrawEgyptians && Egyptian_body && height < Height * 0.9f && !exportPyramidObj && rampMethod == RampMethodType.Integrated)
        {
            for (int i = 0; i < 12; i++)
            {
                // left hand
                GameObject Egyptian = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                Egyptian.name = "Egyptian_left_" + level + "_" + row+"_"+i;
                if (level % 4 == 0)
                {
                    Egyptian.transform.position = objParent.transform.position + new Vector3((base_size / 2 - (1.25f + 0.1f*i) - holeWide * blockwide / 2), height + 3.5f + 0.16f*i, (base_size / 2 - (4.5f + i) * blockwide));
                    Egyptian.transform.localRotation = Quaternion.Euler(RampInclination, RampInclination + 180f, 0.0f);                    
                }
                else
                if (level % 4 == 1)
                {
                    Egyptian.transform.position = objParent.transform.position + new Vector3((base_size / 2 - (4.5f + i) * blockwide), height + 3.5f + 0.16f * i, -(base_size / 2 - (1.25f + 0.1f * i) - holeWide * blockwide / 2));
                    Egyptian.transform.localRotation = Quaternion.Euler(RampInclination, 90.0f+ RampInclination + 180f, 0.0f);
                }
                else
                if (level % 4 == 2)
                {
                    Egyptian.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - (1.25f + 0.1f * i) - holeWide * blockwide / 2), height + 3.5f + 0.16f * i, -(base_size / 2 - (4.5f + i) * blockwide));
                    Egyptian.transform.localRotation = Quaternion.Euler(RampInclination, 180.0f+ RampInclination + 180f, 0.0f);
                }
                else
                if (level % 4 == 3)
                {
                    Egyptian.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - (4.5f + i) * blockwide), height + 3.5f + 0.16f * i, (base_size / 2 - (1.25f + 0.1f * i) - holeWide * blockwide / 2));
                    Egyptian.transform.localRotation = Quaternion.Euler(RampInclination, -90f + RampInclination + 180f, 0.0f);
                }
                //Egyptian.transform.parent = objParent.transform;
                Egyptian.transform.parent = workers_gameObject.transform;
                Egyptian.isStatic = true;
                Egyptian.transform.position = Egyptian.transform.position + new Vector3(0, -2.8f, 0);
                // right hand
                GameObject Egyptian2 = Instantiate(Egyptian_body, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                Egyptian2.name = "Egyptian_right_" + level + "_" + row + "_" + i;
                if (level % 4 == 0)
                {
                    Egyptian2.transform.position = objParent.transform.position + new Vector3((base_size / 2 + (0.75f - 0.1f * i) - holeWide * blockwide / 2), height + 3.5f + 0.16f * i, (base_size / 2 - (4.5f + i) * blockwide));
                    Egyptian2.transform.localRotation = Quaternion.Euler(RampInclination, RampInclination + 180f, 0.0f);
                    Egyptian2.transform.position -= new Vector3(0.25f, 0, 0);
                }
                else
                if (level % 4 == 1)
                {
                    Egyptian2.transform.position = objParent.transform.position + new Vector3((base_size / 2 - (4.5f + i) * blockwide), height + 3.5f + 0.16f * i, -(base_size / 2 + (0.75f - 0.1f * i) - holeWide * blockwide / 2));
                    Egyptian2.transform.localRotation = Quaternion.Euler(RampInclination, 90.0f+ RampInclination + 180f, 0.0f);
                    Egyptian2.transform.position -= new Vector3(0, 0, -0.25f);
                }
                else
                if (level % 4 == 2)
                {
                    Egyptian2.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 + (0.75f - 0.1f * i) - holeWide * blockwide / 2), height + 3.5f + 0.16f * i, -(base_size / 2 - (4.5f + i) * blockwide));
                    Egyptian2.transform.localRotation = Quaternion.Euler(RampInclination, 180.0f+ RampInclination + 180f, 0.0f);
                    Egyptian2.transform.position -= new Vector3(0, 0, 0.25f);
                }
                else
                if (level % 4 == 3)
                {
                    Egyptian2.transform.position = new Vector3(-(base_size / 2 - (4.5f + i) * blockwide), height + 3.5f + 0.16f * i, (base_size / 2 + (0.75f - 0.1f * i) - holeWide * blockwide / 2));
                    Egyptian2.transform.localRotation = Quaternion.Euler(RampInclination, -90f + RampInclination + 180f, 0.0f);
                    Egyptian2.transform.position -= new Vector3(-0.25f, 0, 0);
                }
                //Egyptian2.transform.parent = objParent.transform;
                Egyptian2.transform.parent = workers_gameObject.transform;
                Egyptian2.isStatic = true;
                Egyptian2.transform.position = Egyptian2.transform.position + new Vector3(0, -2.8f, 0);
            }
        }
    }

    private void Draw4Ramps(int level, float base_size, float height, float h, float sep, float length,
                            int row, float last_sepi, float last_length, float last_h,
                            Vector3 last_v0, Vector3 last_v1, float? ierFloorAngle = null)
    {
        if (height < MinHeightSpiralRamp)
            return;

        Transform foundTransform = objParent.transform.Find("Iter_" + level);
        GameObject iter_gameObject = null;
        if (foundTransform != null)
            iter_gameObject = foundTransform.gameObject;
        if (iter_gameObject == null)
            iter_gameObject = objParent;
        GameObject ramp_gameObject = new GameObject();
        ramp_gameObject.name = "GroupRamp_" + level;
        ramp_gameObject.transform.parent = iter_gameObject.transform;
        ramp_gameObject.isStatic = true;
        if (Sequenced)
            ramp_gameObject = objParent;

        // height Change Ramp Conf
        var holeHeight = this.holeHeight;
        var holeWide = this.holeWide;
        if (height > heightChangeRampConf)
        {
            holeHeight = this.holeHeight2;
            holeWide = this.holeWide2;
        }

        float bh2 = blockheight / 2;        
        // angle      
        float a1 = Mathf.Atan(sep / (base_size - sep));
        // Match the IER removal volumes to the ramp floor inclination.
        float a2 = ierFloorAngle ?? Mathf.Atan(h / (base_size - sep));
        // External spiral ramps do not require block removal.
        if (rampMethod != RampMethodType.Spiral || MethodInsideRamp
            || Method8Ramp || Method16Ramp)
        {
            // Ramp 1
            if (minBaseSize4Ramps < base_size && (!Method2Ramp || level % 2 == 1))
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "4Ramp_" + level + "_" + row + "_1";
                if (DrawUntilRow && row > DrawRow)
                    cube.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(-(holeWide - 2) * blockwide / 2, height + blockheight * holeHeight / 2, 0);
                else
                    cube.transform.position = objParent.transform.position + new Vector3((base_size - sep) / 2 - (holeWide - 2) * blockwide / 2, h / 2 + height + blockheight * holeHeight / 2, sep / 2);
                //    cube.transform.position = new Vector3((base_size - sep) / 2, h / 2 + height + blockheight, sep / 2);
                cube.transform.rotation = Quaternion.Euler(0, 90 + radians_to_degrees(a1), radians_to_degrees(a2));
                if (MethodInsideRamp)
                {
                    cube.transform.position += Vector3.left * blockwide;
                    if (DrawUntilRow && row > DrawRow)
                        cube.transform.localScale = new Vector3(last_length * 2 - blockwide, blockheight * (holeHeight + 2), blockwide * (holeWide - 1));
                    else
                        cube.transform.localScale = new Vector3(length - blockwide, blockheight * (holeHeight + 2), blockwide * (holeWide - 1));
                }
                else
                {
                    if (DrawUntilRow && row > DrawRow)
                        cube.transform.localScale = new Vector3(last_length * 2, blockheight * holeHeight, blockwide * holeWide);
                    else
                        cube.transform.localScale = new Vector3(length, blockheight * holeHeight, blockwide * holeWide);
                }

                // initial ramp
                if (directionRampsClockwise && HeightCornerInitialRamp != 0.0f)
                {
                    a2 = Mathf.Atan((h - HeightCornerInitialRamp) / (base_size - sep));
                    float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp / 2);
                    float angle45Rad = 45f * Mathf.Deg2Rad;
                    float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                    cube.transform.position += new Vector3(-initialRampSetback, HeightCornerInitialRamp / 2, 0);
                    cube.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), 90 + radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a2));
                    a2 = Mathf.Atan(h / (base_size - sep));
                }
                if (!directionRampsClockwise && HeightCornerInitialRamp4 != 0.0f)
                {
                    a2 = Mathf.Atan((h - HeightCornerInitialRamp4) / (base_size - sep));
                    float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp4 / 2);
                    float angle45Rad = 45f * Mathf.Deg2Rad;
                    float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                    cube.transform.position += new Vector3(-initialRampSetback, HeightCornerInitialRamp4 / 2, 0);
                    cube.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), 90 + radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a2));
                    a2 = Mathf.Atan(h / (base_size - sep));
                }

                //cube.transform.localScale = new Vector3(length, blockheight * 2, 3 * blockwide);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.isStatic = true;
                cube.AddComponent<DeleteObject>();
                cube.GetComponent<DeleteObject>().generatePyramid = this;
                cube.GetComponent<DeleteObject>().CommonGameObject = objParent;
                cube.GetComponent<DeleteObject>().deleteObject = !Decomisioning;
                cube.GetComponent<DeleteObject>().mainRamp = true;
                cube.GetComponent<MeshRenderer>().enabled = false;
                //cube.GetComponent<ShowHideObject>().hide = true;
                cube.GetComponent<BoxCollider>().isTrigger = true;
                cube1 = cube;
            }

            if (!Method2Ramp || level % 2 == 0)
            {
                // Ramp 2
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "4Ramp_" + level + "_" + row + "_2";
                if (DrawUntilRow && row > DrawRow)
                    cube.transform.position = objParent.transform.position + (Quaternion.Euler(0, 90f, 0) * last_v0 + Quaternion.Euler(0, 90f, 0) * last_v1) / 2 + new Vector3(0, height + blockheight * holeHeight / 2, (holeWide - 2) * blockwide / 2);
                else
                    cube.transform.position = objParent.transform.position + new Vector3(sep / 2, h / 2 + height + blockheight * holeHeight / 2, -(base_size - sep) / 2 + (holeWide - 2) * blockwide / 2);
                //cube.transform.position = new Vector3(sep / 2, h / 2 + height + blockheight, -(base_size - sep) / 2);
                cube.transform.rotation = Quaternion.Euler(0, radians_to_degrees(a1), -radians_to_degrees(a2));
                if (MethodInsideRamp)
                {
                    cube.transform.position += new Vector3(0, 0, blockwide);
                    if (DrawUntilRow && row > DrawRow)
                        cube.transform.localScale = new Vector3(last_length * 2 - blockwide, blockheight * (holeHeight + 2), holeWide * (holeWide - 1));
                    else
                        cube.transform.localScale = new Vector3(length - blockwide, blockheight * (holeHeight + 2), holeWide * (holeWide - 1));
                }
                else
                {
                    if (DrawUntilRow && row > DrawRow)
                        cube.transform.localScale = new Vector3(last_length * 2, blockheight * holeHeight, blockwide * holeWide);
                    else
                        cube.transform.localScale = new Vector3(length, blockheight * holeHeight, blockwide * holeWide);
                }

                // initial ramp
                if (directionRampsClockwise && HeightCornerInitialRamp2 != 0.0f)
                {
                    a2 = Mathf.Atan((h - HeightCornerInitialRamp2) / (base_size - sep));
                    float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp2 / 2);
                    float angle45Rad = 45f * Mathf.Deg2Rad;
                    float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                    cube.transform.position += new Vector3(0, HeightCornerInitialRamp2 / 2, initialRampSetback);
                    cube.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
                    a2 = Mathf.Atan(h / (base_size - sep));
                }
                if (!directionRampsClockwise && HeightCornerInitialRamp3 != 0.0f)
                {
                    a2 = Mathf.Atan((h - HeightCornerInitialRamp3) / (base_size - sep));
                    float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp3 / 2);
                    float angle45Rad = 45f * Mathf.Deg2Rad;
                    float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                    cube.transform.position += new Vector3(0, HeightCornerInitialRamp3 / 2, initialRampSetback);
                    cube.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
                    a2 = Mathf.Atan(h / (base_size - sep));
                }

                //cube.transform.localScale = new Vector3(length, blockheight * 2, 3 * blockwide);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.isStatic = true;
                cube.AddComponent<DeleteObject>();
                cube.GetComponent<DeleteObject>().generatePyramid = this;
                cube.GetComponent<DeleteObject>().CommonGameObject = objParent;
                cube.GetComponent<DeleteObject>().deleteObject = !Decomisioning;
                cube.GetComponent<MeshRenderer>().enabled = false;
                //cube.GetComponent<ShowHideObject>().hide = true;
                cube.GetComponent<BoxCollider>().isTrigger = true;
                cube2 = cube;
            }

            // Ramp 3
            if (minBaseSize4Ramps < base_size && (!Method2Ramp || level % 2 == 1))
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "4Ramp_" + level + "_" + row + "_3";
                if (DrawUntilRow && row > DrawRow)
                    cube.transform.position = objParent.transform.position + (Quaternion.Euler(0, 180f, 0) * last_v0 + Quaternion.Euler(0, 180f, 0) * last_v1) / 2 + new Vector3((holeWide - 2) * blockwide / 2, height + blockheight * holeHeight / 2, 0);
                else
                    cube.transform.position = objParent.transform.position + new Vector3(-(base_size - sep) / 2 + (holeWide - 2) * blockwide / 2, h / 2 + height + blockheight * holeHeight / 2, -sep / 2);
                cube.transform.rotation = Quaternion.Euler(0, 90 + radians_to_degrees(a1), -radians_to_degrees(a2));
                //cube.transform.position = new Vector3(-(base_size - sep) / 2, h / 2 + height + blockheight, -sep / 2);
                cube.transform.rotation = Quaternion.Euler(0, 90 + radians_to_degrees(a1), -radians_to_degrees(a2));
                if (MethodInsideRamp)
                {
                    cube.transform.position -= Vector3.left * blockwide;
                    if (DrawUntilRow && row > DrawRow)
                        cube.transform.localScale = new Vector3(last_length * 2 - blockwide, blockheight * (holeHeight + 2), blockwide * (holeWide - 1));
                    else
                        cube.transform.localScale = new Vector3(length - blockwide, blockheight * (holeHeight + 2), blockwide * (holeWide - 1));
                }
                else
                {
                    if (DrawUntilRow && row > DrawRow)
                        cube.transform.localScale = new Vector3(last_length * 2, blockheight * holeHeight, blockwide * holeWide);
                    else
                        cube.transform.localScale = new Vector3(length, blockheight * holeHeight, blockwide * holeWide);
                }

                // initial ramp
                if (directionRampsClockwise && HeightCornerInitialRamp3 != 0.0f)
                {
                    a2 = Mathf.Atan((h - HeightCornerInitialRamp3) / (base_size - sep));
                    float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp3 / 2);
                    float angle45Rad = 45f * Mathf.Deg2Rad;
                    float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                    cube.transform.position += new Vector3(initialRampSetback, HeightCornerInitialRamp3 / 2, 0);
                    cube.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), 90 + radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
                    a2 = Mathf.Atan(h / (base_size - sep));
                }
                if (!directionRampsClockwise && HeightCornerInitialRamp2 != 0.0f)
                {
                    a2 = Mathf.Atan((h - HeightCornerInitialRamp2) / (base_size - sep));
                    float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp2 / 2);
                    float angle45Rad = 45f * Mathf.Deg2Rad;
                    float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                    cube.transform.position += new Vector3(initialRampSetback, HeightCornerInitialRamp2 / 2, 0);
                    cube.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), 90 + radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
                    a2 = Mathf.Atan(h / (base_size - sep));
                }

                //cube.transform.localScale = new Vector3(length, blockheight * 2, 3 * blockwide);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.isStatic = true;
                cube.AddComponent<DeleteObject>();
                cube.GetComponent<DeleteObject>().generatePyramid = this;
                cube.GetComponent<DeleteObject>().CommonGameObject = objParent;
                cube.GetComponent<DeleteObject>().deleteObject = !Decomisioning;
                cube.GetComponent<MeshRenderer>().enabled = false;
                //cube.GetComponent<ShowHideObject>().hide = true;
                cube.GetComponent<BoxCollider>().isTrigger = true;
                cube3 = cube;
            }

            if (!Method2Ramp || level % 2 == 0)
            {
                // Ramp 4
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "4Ramp_" + level + "_" + row + "_4";
                if (DrawUntilRow && row > DrawRow)
                    cube.transform.position = objParent.transform.position + (Quaternion.Euler(0, 270f, 0) * last_v0 + Quaternion.Euler(0, 270f, 0) * last_v1) / 2 + new Vector3(0, height + blockheight * holeHeight / 2, -(holeWide - 2) * blockwide / 2);
                else
                    cube.transform.position = objParent.transform.position + new Vector3(-sep / 2, h / 2 + height + blockheight * holeHeight / 2, (base_size - sep) / 2 - (holeWide - 2) * blockwide / 2);
                //cube.transform.position = new Vector3(-sep / 2, h / 2 + height + blockheight, (base_size - sep) / 2);
                cube.transform.rotation = Quaternion.Euler(0, radians_to_degrees(a1), radians_to_degrees(a2));
                if (MethodInsideRamp)
                {
                    cube.transform.position -= new Vector3(0, 0, blockwide);
                    if (DrawUntilRow && row > DrawRow)
                        cube.transform.localScale = new Vector3(last_length * 2 - blockwide, blockheight * (holeHeight + 2), blockwide * (holeWide - 1));
                    else
                        cube.transform.localScale = new Vector3(length - blockwide, blockheight * (holeHeight + 2), blockwide * (holeWide - 1));
                }
                else
                {
                    if (DrawUntilRow && row > DrawRow)
                        cube.transform.localScale = new Vector3(last_length * 2, blockheight * holeHeight, blockwide * holeWide);
                    else
                        cube.transform.localScale = new Vector3(length, blockheight * holeHeight, blockwide * holeWide);
                }

                // initial ramp
                if (directionRampsClockwise && HeightCornerInitialRamp4 != 0.0f)
                {
                    a2 = Mathf.Atan((h - HeightCornerInitialRamp4) / (base_size - sep));
                    float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp4 / 2);
                    float angle45Rad = 45f * Mathf.Deg2Rad;
                    float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                    cube.transform.position += new Vector3(0, HeightCornerInitialRamp4 / 2, -initialRampSetback);
                    cube.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a2));
                    a2 = Mathf.Atan(h / (base_size - sep));
                }
                if (!directionRampsClockwise && HeightCornerInitialRamp != 0.0f)
                {
                    a2 = Mathf.Atan((h - HeightCornerInitialRamp) / (base_size - sep));
                    float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp / 2);
                    float angle45Rad = 45f * Mathf.Deg2Rad;
                    float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                    cube.transform.position += new Vector3(0, HeightCornerInitialRamp / 2, -initialRampSetback);
                    cube.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a2));
                    a2 = Mathf.Atan(h / (base_size - sep));
                }

                //cube.transform.localScale = new Vector3(length, blockheight * 2, 3 * blockwide);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.isStatic = true;
                cube.AddComponent<DeleteObject>();
                cube.GetComponent<DeleteObject>().generatePyramid = this;
                cube.GetComponent<DeleteObject>().CommonGameObject = objParent;
                cube.GetComponent<DeleteObject>().deleteObject = !Decomisioning;
                cube.GetComponent<MeshRenderer>().enabled = false;
                //cube.GetComponent<ShowHideObject>().hide = true;
                cube.GetComponent<BoxCollider>().isTrigger = true;
                cube4 = cube;
            }

            // ramp corner wide
            // not remove blocks in the first level
            if (level > 0)
            {
                float holeDiag = MathF.Sqrt(((holeWide + 1) * blockwide) * ((holeWide + 1) * blockwide));
                // Ramp 1
                if (minBaseSize4Ramps < base_size && (!Method2Ramp || level % 2 == 1))
                {
                    GameObject cube_c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube_c.name = "4Ramp-corner_" + level + "_" + row + "_1";
                    cube_c.transform.position = objParent.transform.position + new Vector3((base_size / 2) - holeDiag / 2, height + holeHeight * blockheight * 3 / 2, (base_size / 2) - holeDiag / 2);
                    cube_c.transform.localScale = new Vector3((holeWide + 1) * blockwide, holeHeight * blockheight * 3, (holeWide + 1) * blockwide);
                    //cube_c.transform.parent = objParent.transform;
                    cube_c.transform.parent = ramp_gameObject.transform;
                    cube_c.isStatic = true;
                    cube_c.AddComponent<DeleteObject>();
                    cube_c.GetComponent<DeleteObject>().generatePyramid = this;
                    cube_c.GetComponent<DeleteObject>().CommonGameObject = objParent;
                    cube_c.GetComponent<DeleteObject>().deleteObject = !Decomisioning;
                    cube_c.GetComponent<MeshRenderer>().enabled = false;
                    cube_c.GetComponent<BoxCollider>().isTrigger = true;
                }
                // Ramp 2
                if (!Method2Ramp || level % 2 == 0)
                {
                    GameObject cube_c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube_c.name = "4Ramp-corner_" + level + "_" + row + "_2";
                    cube_c.transform.position = objParent.transform.position + new Vector3((base_size / 2) - holeDiag / 2, height + holeHeight * blockheight * 3 / 2, -(base_size / 2) + holeDiag / 2);
                    cube_c.transform.localScale = new Vector3((holeWide + 1) * blockwide, holeHeight * blockheight * 3, (holeWide + 1) * blockwide);
                    //cube_c.transform.parent = objParent.transform;
                    cube_c.transform.parent = ramp_gameObject.transform;
                    cube_c.isStatic = true;
                    cube_c.AddComponent<DeleteObject>();
                    cube_c.GetComponent<DeleteObject>().generatePyramid = this;
                    cube_c.GetComponent<DeleteObject>().CommonGameObject = objParent;
                    cube_c.GetComponent<DeleteObject>().deleteObject = !Decomisioning;
                    cube_c.GetComponent<MeshRenderer>().enabled = false;
                    cube_c.GetComponent<BoxCollider>().isTrigger = true;
                }

                if (minBaseSize4Ramps < base_size && (!Method2Ramp || level % 2 == 1))
                {
                    GameObject cube_c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube_c.name = "4Ramp-corner_" + level + "_" + row + "_3";
                    cube_c.transform.position = objParent.transform.position + new Vector3(-(base_size / 2) + holeDiag / 2, height + holeHeight * blockheight * 3 / 2, -(base_size / 2) + holeDiag / 2);
                    cube_c.transform.localScale = new Vector3((holeWide + 1) * blockwide, holeHeight * blockheight * 3, (holeWide + 1) * blockwide);
                    //cube_c.transform.parent = objParent.transform;
                    cube_c.transform.parent = ramp_gameObject.transform;
                    cube_c.isStatic = true;
                    cube_c.AddComponent<DeleteObject>();
                    cube_c.GetComponent<DeleteObject>().generatePyramid = this;
                    cube_c.GetComponent<DeleteObject>().CommonGameObject = objParent;
                    cube_c.GetComponent<DeleteObject>().deleteObject = !Decomisioning;
                    cube_c.GetComponent<MeshRenderer>().enabled = false;
                    cube_c.GetComponent<BoxCollider>().isTrigger = true;
                }

                if (!Method2Ramp || level % 2 == 0)
                {
                    GameObject cube_c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube_c.name = "4Ramp-corner_" + level + "_" + row + "_4";
                    cube_c.transform.position = objParent.transform.position + new Vector3(-(base_size / 2) + holeDiag / 2, height + holeHeight * blockheight * 3 / 2, (base_size / 2) - holeDiag / 2);
                    cube_c.transform.localScale = new Vector3((holeWide + 1) * blockwide, holeHeight * blockheight * 3, (holeWide + 1) * blockwide);
                    //cube_c.transform.parent = objParent.transform;
                    cube_c.transform.parent = ramp_gameObject.transform;
                    cube_c.isStatic = true;
                    cube_c.AddComponent<DeleteObject>();
                    cube_c.GetComponent<DeleteObject>().generatePyramid = this;
                    cube_c.GetComponent<DeleteObject>().CommonGameObject = objParent;
                    cube_c.GetComponent<DeleteObject>().deleteObject = !Decomisioning;
                    cube_c.GetComponent<MeshRenderer>().enabled = false;
                    cube_c.GetComponent<BoxCollider>().isTrigger = true;
                }
            }
        }

        // ramp floor
        // Match the floor inclination to the transport geometry.
        a2 = ierFloorAngle ?? Mathf.Atan(h / (base_size - sep));
        GameObject cubefloor = null;        
        if (minBaseSize4Ramps < base_size && DrawFloor && (!Method2Ramp || level % 2 == 1))
        {            
            cubefloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubefloor.name = "4Ramp_floor_" + level + "_" + row + "_1";
            cubefloor.tag = "Ramp";
            if (DrawUntilRow && row > DrawRow)
                cubefloor.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(-(holeWide - 2) * blockwide / 2, height - bh2, 0);
            else
                cubefloor.transform.position = objParent.transform.position + new Vector3((base_size - sep) / 2 - (holeWide - 2) * blockwide / 2, h / 2 + height - bh2, sep / 2);
            cubefloor.transform.position -= new Vector3(0.7f, 0, 0);
            if (setback)
                cubefloor.transform.position += new Vector3(setbackWide / 2, 0, 0);
            if (MethodInsideRamp)
                cubefloor.transform.position -= new Vector3(blockwide, 0, 0);
            //cubefloor.transform.position = new Vector3((base_size - sep) / 2 - 1, h / 2 + height - bh2, sep / 2);
            if (DrawUntilRow && row > DrawRow)
                if (setback)
                    cubefloor.transform.localScale = new Vector3(last_length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide + setbackWide);
                else
                    cubefloor.transform.localScale = new Vector3(last_length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide);
            else
            {
                if (setback)
                    cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide + setbackWide);
                else
                    cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide);
                if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                    cubefloor.transform.localScale = new Vector3(length + (blockwide * spiralRampSeparation), bh2 + 0.4f, holeWide * blockwide);
            }
            cubefloor.transform.rotation = Quaternion.Euler(0, 90 + radians_to_degrees(a1), radians_to_degrees(a2));

            // initial ramp
            if (directionRampsClockwise && HeightCornerInitialRamp != 0.0f)
            {
                a2 = Mathf.Atan((h - HeightCornerInitialRamp) / (base_size - sep));
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cubefloor.transform.position += new Vector3(-initialRampSetback, HeightCornerInitialRamp / 2, 0);
                cubefloor.transform.rotation = Quaternion.Euler(-3*Mathf.Tan(angle45Rad - pyramidAngleRad), 90 + radians_to_degrees(a1) + 12*Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a2));
                a2 = Mathf.Atan(h / (base_size - sep));
            }
            if (!directionRampsClockwise && HeightCornerInitialRamp4 != 0.0f)
            {
                a2 = Mathf.Atan((h - HeightCornerInitialRamp4) / (base_size - sep));
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp4 / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cubefloor.transform.position += new Vector3(-initialRampSetback, HeightCornerInitialRamp4 / 2, 0);
                cubefloor.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), 90 + radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a2));
                a2 = Mathf.Atan(h / (base_size - sep));
            }

            //cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 1, bh2 + 0.4f, 3 * blockwide);
            //cubefloor.transform.parent = objParent.transform;
            cubefloor.transform.parent = ramp_gameObject.transform;
            if (rampMethod == RampMethodType.Spiral && optionRamp == 1)
                AlignSpiralFloor(cubefloor, 0, base_size, height,
                    spiralDrawHeight, spiralDrawLength,
                    spiralDrawSetback, spiralDrawFraction);
            cubefloor.GetComponent<MeshRenderer>().material = m_Material;
            if (m_Material_floor)
                cubefloor.GetComponent<MeshRenderer>().material = m_Material_floor;
            cubefloor.isStatic = true;
            cubefloor1 = cubefloor;

            if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                DrawSteppedEmbankment(cubefloor, false);
        }

        if (DrawFloor && (!Method2Ramp || level % 2 == 0))
        {
            cubefloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubefloor.name = "4Ramp_floor_" + level + "_" + row + "_2";
            cubefloor.tag = "Ramp";
            if (DrawUntilRow && row > DrawRow)
                cubefloor.transform.position = objParent.transform.position + (Quaternion.Euler(0, 90f, 0) * last_v0 + Quaternion.Euler(0, 90f, 0) * last_v1) / 2 + new Vector3(0, height - bh2, (holeWide - 2) * blockwide / 2);
            else
                cubefloor.transform.position = objParent.transform.position + new Vector3(sep / 2, h / 2 + height - bh2, -(base_size - sep) / 2 + (holeWide - 2) * blockwide / 2);
            cubefloor.transform.position -= new Vector3(0, 0, -0.7f);
            if (setback)
                cubefloor.transform.position += new Vector3(0, 0, -setbackWide / 2);
            if (MethodInsideRamp)
                cubefloor.transform.position -= new Vector3(0, 0, -blockwide);
            //cubefloor.transform.position = new Vector3(sep / 2, h / 2 + height - bh2, -(base_size - sep) / 2 + 1);
            cubefloor.transform.rotation = Quaternion.Euler(0, radians_to_degrees(a1), -radians_to_degrees(a2));
            if (DrawUntilRow && row > DrawRow)
            {
                if (setback)
                    cubefloor.transform.localScale = new Vector3(last_length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide + setbackWide);
                else
                    cubefloor.transform.localScale = new Vector3(last_length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide);
            }
            else
            {
                if (setback)
                    cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide + setbackWide);
                else
                    cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide);
                if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                    cubefloor.transform.localScale = new Vector3(length + (blockwide * spiralRampSeparation), bh2 + 0.4f, holeWide * blockwide);
            }

            // initial ramp
            if (directionRampsClockwise && HeightCornerInitialRamp2 != 0.0f)
            {
                a2 = Mathf.Atan((h - HeightCornerInitialRamp2) / (base_size - sep));
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp2 / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cubefloor.transform.position += new Vector3(0, HeightCornerInitialRamp2 / 2, initialRampSetback);
                cubefloor.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
                a2 = Mathf.Atan(h / (base_size - sep));
            }
            if (!directionRampsClockwise && HeightCornerInitialRamp3 != 0.0f)
            {
                a2 = Mathf.Atan((h - HeightCornerInitialRamp3) / (base_size - sep));
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp3 / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cubefloor.transform.position += new Vector3(0, HeightCornerInitialRamp3 / 2, initialRampSetback);
                cubefloor.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
                a2 = Mathf.Atan(h / (base_size - sep));
            }

            //cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 1, bh2 + 0.4f, 3 * blockwide);
            //cubefloor.transform.parent = objParent.transform;
            cubefloor.transform.parent = ramp_gameObject.transform;
            if (rampMethod == RampMethodType.Spiral && optionRamp == 1)
                AlignSpiralFloor(cubefloor, 1, base_size, height,
                    spiralDrawHeight, spiralDrawLength,
                    spiralDrawSetback, spiralDrawFraction);
            cubefloor.GetComponent<MeshRenderer>().material = m_Material;
            if (m_Material_floor)
                cubefloor.GetComponent<MeshRenderer>().material = m_Material_floor;
            cubefloor.isStatic = true;
            cubefloor2 = cubefloor;

            if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                DrawSteppedEmbankment(cubefloor, false);
        }

        if (minBaseSize4Ramps < base_size && DrawFloor && (!Method2Ramp || level % 2 == 1))
        {
            cubefloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubefloor.name = "4Ramp_floor_" + level + "_" + row + "_3";
            cubefloor.tag = "Ramp";
            if (DrawUntilRow && row > DrawRow)
                cubefloor.transform.position = objParent.transform.position + (Quaternion.Euler(0, 180f, 0) * last_v0 + Quaternion.Euler(0, 180f, 0) * last_v1) / 2 + new Vector3((holeWide - 2) * blockwide / 2, height - bh2, 0);
            else
                cubefloor.transform.position = objParent.transform.position + new Vector3(-(base_size - sep) / 2 + (holeWide - 2) * blockwide / 2, h / 2 + height - bh2, -sep / 2);
            cubefloor.transform.position -= new Vector3(-0.7f, 0, 0);
            if (setback)
                cubefloor.transform.position += new Vector3(-setbackWide / 2, 0, 0);
            if (MethodInsideRamp)
                cubefloor.transform.position -= new Vector3(-blockwide, 0, 0);
            //cubefloor.transform.position = new Vector3(-(base_size - sep) / 2 + 1, h / 2 + height - bh2, -sep / 2);
            cubefloor.transform.rotation = Quaternion.Euler(0, 90 + radians_to_degrees(a1), -radians_to_degrees(a2));
            if (DrawUntilRow && row > DrawRow)
            {
                if (setback)
                    cubefloor.transform.localScale = new Vector3(last_length + 2 * blockwide - 2, bh2 + 0.5f, holeWide * blockwide + setbackWide);
                else
                    cubefloor.transform.localScale = new Vector3(last_length + 2 * blockwide - 2, bh2 + 0.5f, holeWide * blockwide);
            }
            else
            {
                if (setback)
                    cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 2, bh2 + 0.5f, holeWide * blockwide + setbackWide);
                else
                    cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide);
                if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                    cubefloor.transform.localScale = new Vector3(length + (blockwide * spiralRampSeparation), bh2 + 0.4f, holeWide * blockwide);
            }

            if (directionRampsClockwise && HeightCornerInitialRamp3 != 0.0f)
            {
                a2 = Mathf.Atan((h - HeightCornerInitialRamp3) / (base_size - sep));
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp3 / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cubefloor.transform.position += new Vector3(initialRampSetback, HeightCornerInitialRamp3 / 2, 0);
                cubefloor.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), 90 + radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
                a2 = Mathf.Atan(h / (base_size - sep));
            }
            if (!directionRampsClockwise && HeightCornerInitialRamp2 != 0.0f)
            {
                a2 = Mathf.Atan((h - HeightCornerInitialRamp2) / (base_size - sep));
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp2 / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cubefloor.transform.position += new Vector3(initialRampSetback, HeightCornerInitialRamp2 / 2, 0);
                cubefloor.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), 90 + radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), -radians_to_degrees(a2));
                a2 = Mathf.Atan(h / (base_size - sep));
            }

            //cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 1, bh2 + 0.4f, 3 * blockwide);
            //cubefloor.transform.parent = objParent.transform;
            cubefloor.transform.parent = ramp_gameObject.transform;
            if (rampMethod == RampMethodType.Spiral && optionRamp == 1)
                AlignSpiralFloor(cubefloor, 2, base_size, height,
                    spiralDrawHeight, spiralDrawLength,
                    spiralDrawSetback, spiralDrawFraction);
            cubefloor.GetComponent<MeshRenderer>().material = m_Material;
            if (m_Material_floor)
                cubefloor.GetComponent<MeshRenderer>().material = m_Material_floor;
            cubefloor.isStatic = true;
            cubefloor3 = cubefloor;

            if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                DrawSteppedEmbankment(cubefloor, false);
        }
        
        if (DrawFloor && (!Method2Ramp || level % 2 == 0))
        {
            cubefloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubefloor.name = "4Ramp_floor_" + level + "_" + row + "_4";
            cubefloor.tag = "Ramp";
            if (DrawUntilRow && row > DrawRow)
                cubefloor.transform.position = objParent.transform.position + (Quaternion.Euler(0, 270f, 0) * last_v0 + Quaternion.Euler(0, 270f, 0) * last_v1) / 2 + new Vector3(0, height - bh2, -(holeWide - 2) * blockwide / 2);
            else
                cubefloor.transform.position = objParent.transform.position + new Vector3(-sep / 2, h / 2 + height - bh2, (base_size - sep) / 2 - (holeWide - 2) * blockwide / 2);
            cubefloor.transform.position -= new Vector3(0, 0, 0.7f);
            if (setback)
                cubefloor.transform.position += new Vector3(0, 0, setbackWide / 2);
            if (MethodInsideRamp)
                cubefloor.transform.position -= new Vector3(0, 0, blockwide);
            //cubefloor.transform.position = new Vector3(-sep / 2, h / 2 + height - bh2, (base_size - sep) / 2 - 1);
            cubefloor.transform.rotation = Quaternion.Euler(0, radians_to_degrees(a1), radians_to_degrees(a2));
            if (DrawUntilRow && row > DrawRow)
            {
                if (setback)
                    cubefloor.transform.localScale = new Vector3(last_length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide + setbackWide);
                else
                    cubefloor.transform.localScale = new Vector3(last_length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide);
            }
            else
            {
                if (setback)
                    cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide + setbackWide);
                else
                    cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 2, bh2 + 0.4f, holeWide * blockwide);
                if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                    cubefloor.transform.localScale = new Vector3(length + (blockwide * spiralRampSeparation), bh2 + 0.4f, holeWide * blockwide);
            }

            // initial ramp
            if (directionRampsClockwise && HeightCornerInitialRamp4 != 0.0f)
            {
                a2 = Mathf.Atan((h - HeightCornerInitialRamp4) / (base_size - sep));
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp4 / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cubefloor.transform.position += new Vector3(0, HeightCornerInitialRamp4 / 2, -initialRampSetback);
                cubefloor.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a2));
                a2 = Mathf.Atan(h / (base_size - sep));
            }
            if (!directionRampsClockwise && HeightCornerInitialRamp != 0.0f)
            {
                a2 = Mathf.Atan((h - HeightCornerInitialRamp) / (base_size - sep));
                float initialRampSetback = CalculateSetbackForHeight(HeightCornerInitialRamp / 2);
                float angle45Rad = 45f * Mathf.Deg2Rad;
                float pyramidAngleRad = PyramidInclination * Mathf.Deg2Rad;
                cubefloor.transform.position += new Vector3(0, HeightCornerInitialRamp / 2, -initialRampSetback);
                cubefloor.transform.rotation = Quaternion.Euler(-3 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a1) + 12 * Mathf.Tan(angle45Rad - pyramidAngleRad), radians_to_degrees(a2));
                a2 = Mathf.Atan(h / (base_size - sep));
            }

            //cubefloor.transform.localScale = new Vector3(length + 2 * blockwide - 1, bh2 + 0.4f, 3 * blockwide);
            //cubefloor.transform.parent = objParent.transform;
            cubefloor.transform.parent = ramp_gameObject.transform;
            if (rampMethod == RampMethodType.Spiral && optionRamp == 1)
                AlignSpiralFloor(cubefloor, 3, base_size, height,
                    spiralDrawHeight, spiralDrawLength,
                    spiralDrawSetback, spiralDrawFraction);
            cubefloor.GetComponent<MeshRenderer>().material = m_Material;
            if (m_Material_floor)
                cubefloor.GetComponent<MeshRenderer>().material = m_Material_floor;
            cubefloor.isStatic = true;
            cubefloor4 = cubefloor;

            if (rampMethod == RampMethodType.Spiral || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner)
                DrawSteppedEmbankment(cubefloor, false);
        }
        
        // ramp wall
        GameObject cubewall = null;        
        if (minBaseSize4Ramps < base_size && DrawWall && (!Method2Ramp || level % 2 == 1))
        {
            a2 = ierFloorAngle ?? Mathf.Atan((h - HeightCornerInitialRamp) / (base_size - sep));
            if (!directionRampsClockwise && HeightCornerInitialRamp4 != 0.0f)
                a2 = Mathf.Atan((h - HeightCornerInitialRamp4) / (base_size - sep));

            cubewall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubewall.name = "4Ramp_wall_" + level + "_" + row + "_1";
            cubewall.tag = "Ramp";
            if (DrawUntilRow && row > DrawRow)
                cubewall.transform.position = objParent.transform.position + (last_v0 + last_v1) / 2 + new Vector3(-(holeWide - 1) * blockwide, height + blockheight * holeHeight / 2, 0);
            else
                cubewall.transform.position = objParent.transform.position + new Vector3((base_size - sep) / 2 - (holeWide - 1) * blockwide, h / 2 + height + blockheight * holeHeight / 2, sep / 2);
            //cubewall.transform.position = new Vector3((base_size - sep) / 2 - 1.5f * blockwide, h / 2 + height + blockheight, sep / 2);
            cubewall.transform.rotation = Quaternion.Euler(0, 90 + radians_to_degrees(a1), radians_to_degrees(a2));
            if (MethodInsideRamp)
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.localScale = new Vector3(last_length - (holeWide + 2) * blockwide * 2, blockheight * (holeHeight + 2), 0.1f);
                else
                    cubewall.transform.localScale = new Vector3(length - (holeWide + 2) * blockwide * 2, blockheight * (holeHeight + 2), 0.1f);
            }
            else
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.localScale = new Vector3(last_length - (holeWide + 1) * blockwide * 2, blockheight * holeHeight, 0.1f);
                else
                    cubewall.transform.localScale = new Vector3(length - (holeWide + 1) * blockwide * 2, blockheight * holeHeight, 0.1f);
            }
            //cubewall.transform.localScale = new Vector3(length - 7 * blockwide, blockheight * 3, 0.1f);
            //cubewall.transform.parent = objParent.transform;
            cubewall.transform.parent = ramp_gameObject.transform;
            cubewall.GetComponent<MeshRenderer>().material = m_Material;
            cubewall.isStatic = true;
            cubewall1 = cubewall;
        }
        
        if (DrawWall && (!Method2Ramp || level % 2 == 0))
        {
            a2 = ierFloorAngle ?? Mathf.Atan((h - HeightCornerInitialRamp2) / (base_size - sep));
            if (!directionRampsClockwise && HeightCornerInitialRamp != 0.0f)
                a2 = Mathf.Atan((h - HeightCornerInitialRamp) / (base_size - sep));
            cubewall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubewall.name = "4Ramp_wall_" + level + "_" + row + "_2";
            cubewall.tag = "Ramp";
            if (DrawUntilRow && row > DrawRow)
                cubewall.transform.position = objParent.transform.position + (Quaternion.Euler(0, 90f, 0) * last_v0 + Quaternion.Euler(0, 90f, 0) * last_v1) / 2 + new Vector3(0, height + blockheight * holeHeight / 2, (holeWide - 1) * blockwide);
            else
                cubewall.transform.position = objParent.transform.position + new Vector3(sep / 2, h / 2 + height + blockheight * holeHeight / 2, -(base_size - sep) / 2 + (holeWide - 1) * blockwide);
            //cubewall.transform.position = new Vector3(sep / 2, h / 2 + height + blockheight, -(base_size - sep) / 2 + 1.5f * blockwide);
            cubewall.transform.rotation = Quaternion.Euler(0, radians_to_degrees(a1), -radians_to_degrees(a2));
            if (MethodInsideRamp)
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.localScale = new Vector3(last_length - (holeWide + 2) * blockwide * 2, blockheight * (holeHeight+2), 0.1f);
                else
                    cubewall.transform.localScale = new Vector3(length - (holeWide + 2) * blockwide * 2, blockheight * (holeHeight + 2), 0.1f);
            }
            else
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.localScale = new Vector3(last_length - (holeWide + 1) * blockwide * 2, blockheight * holeHeight, 0.1f);
                else
                    cubewall.transform.localScale = new Vector3(length - (holeWide + 1) * blockwide * 2, blockheight * holeHeight, 0.1f);
            }
            //cubewall.transform.localScale = new Vector3(length - 7 * blockwide, blockheight * 3, 0.1f);
            //cubewall.transform.parent = objParent.transform;
            cubewall.transform.parent = ramp_gameObject.transform;
            cubewall.GetComponent<MeshRenderer>().material = m_Material;
            cubewall.isStatic = true;
            cubewall2 = cubewall;
        }
        
        if (minBaseSize4Ramps < base_size && DrawWall && (!Method2Ramp || level % 2 == 1))
        {
            a2 = ierFloorAngle ?? Mathf.Atan((h - HeightCornerInitialRamp3) / (base_size - sep));
            if (!directionRampsClockwise && HeightCornerInitialRamp2 != 0.0f)
                a2 = Mathf.Atan((h - HeightCornerInitialRamp2) / (base_size - sep));
            cubewall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubewall.name = "4Ramp_wall_" + level + "_" + row + "_3";
            cubewall.tag = "Ramp";
            if (DrawUntilRow && row > DrawRow)
                cubewall.transform.position = objParent.transform.position + (Quaternion.Euler(0, 180f, 0) * last_v0 + Quaternion.Euler(0, 180f, 0) * last_v1) / 2 + new Vector3((holeWide - 1) * blockwide, height + blockheight * holeHeight / 2, 0);
            else
                cubewall.transform.position = objParent.transform.position + new Vector3(-(base_size - sep) / 2 + (holeWide - 1) * blockwide, h / 2 + height + blockheight * holeHeight / 2, -sep / 2);
            //cubewall.transform.position = new Vector3(-(base_size - sep) / 2 + 1.5f * blockwide, h / 2 + height + blockheight, -sep / 2);
            cubewall.transform.rotation = Quaternion.Euler(0, 90 + radians_to_degrees(a1), -radians_to_degrees(a2));
            if (MethodInsideRamp)
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.localScale = new Vector3(last_length - (holeWide + 2) * blockwide * 2, blockheight * (holeHeight + 2), 0.1f);
                else
                    cubewall.transform.localScale = new Vector3(length - (holeWide + 2) * blockwide * 2, blockheight * (holeHeight + 2), 0.1f);
            }
            else
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.localScale = new Vector3(last_length - (holeWide + 1) * blockwide * 2, blockheight * holeHeight, 0.1f);
                else
                    cubewall.transform.localScale = new Vector3(length - (holeWide + 1) * blockwide * 2, blockheight * holeHeight, 0.1f);
            }
            //cubewall.transform.localScale = new Vector3(length - 7 * blockwide, blockheight * 3, 0.1f);
            //cubewall.transform.parent = objParent.transform;
            cubewall.transform.parent = ramp_gameObject.transform;
            cubewall.GetComponent<MeshRenderer>().material = m_Material;
            cubewall.isStatic = true;
            cubewall3 = cubewall;
        }
        
        if (DrawWall && (!Method2Ramp || level % 2 == 0))
        {
            a2 = ierFloorAngle ?? Mathf.Atan((h - HeightCornerInitialRamp4) / (base_size - sep));
            if (!directionRampsClockwise && HeightCornerInitialRamp3 != 0.0f)
                a2 = Mathf.Atan((h - HeightCornerInitialRamp3) / (base_size - sep));
            cubewall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubewall.name = "4Ramp_wall_" + level + "_" + row + "_4";
            cubewall.tag = "Ramp";
            if (DrawUntilRow && row > DrawRow)
                cubewall.transform.position = objParent.transform.position + (Quaternion.Euler(0, 270f, 0) * last_v0 + Quaternion.Euler(0, 270f, 0) * last_v1) / 2 + new Vector3(0, height + blockheight * holeHeight/2, -(holeWide - 1) * blockwide);
            else
                cubewall.transform.position = objParent.transform.position + new Vector3(-sep / 2, h / 2 + height + blockheight * holeHeight/2, (base_size - sep) / 2 - (holeWide - 1) * blockwide);
            //cubewall.transform.position = new Vector3(-sep / 2, h / 2 + height + blockheight, (base_size - sep) / 2 - 1.5f * blockwide);
            cubewall.transform.rotation = Quaternion.Euler(0, radians_to_degrees(a1), radians_to_degrees(a2));
            if (MethodInsideRamp)
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.localScale = new Vector3(last_length - (holeWide + 2) * blockwide * 2, blockheight * (holeHeight + 2), 0.1f);
                else
                    cubewall.transform.localScale = new Vector3(length - (holeWide + 2) * blockwide * 2, blockheight * (holeHeight + 2), 0.1f);
            }
            else
            {
                if (DrawUntilRow && row > DrawRow)
                    cubewall.transform.localScale = new Vector3(last_length - (holeWide + 1) * blockwide * 2, blockheight * holeHeight, 0.1f);
                else
                    cubewall.transform.localScale = new Vector3(length - (holeWide + 1) * blockwide * 2, blockheight * holeHeight, 0.1f);
            }
            //cubewall.transform.localScale = new Vector3(length - 7 * blockwide, blockheight * 3, 0.1f);
            //cubewall.transform.parent = objParent.transform;
            cubewall.transform.parent = ramp_gameObject.transform;
            cubewall.GetComponent<MeshRenderer>().material = m_Material;
            cubewall.isStatic = true;
            cubewall4 = cubewall;
        }
        
        // corner floor
        if (DrawFloor)
        {
            float holeDiag = MathF.Sqrt((holeWide * blockwide) * (holeWide * blockwide));
            if (minBaseSize4Ramps < base_size && (!Method2Ramp || level % 2 == 1))
            {
                GameObject cubecorner = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubecorner.name = "4Ramp_corner_" + level + "_" + row + "_1";
                cubecorner.tag = "Ramp";
                cubecorner.transform.position = objParent.transform.position + new Vector3((base_size / 2 - holeDiag), height, (base_size / 2 - holeDiag));
                if (setback)
                    cubecorner.transform.position += new Vector3(setbackWide, 0, setbackWide);
                cubecorner.transform.localRotation = Quaternion.Euler(100.0f, -27.0f, -32.0f);
                if (setback)
                    cubecorner.transform.localScale = new Vector3(holeWide * blockwide * 2 + setbackWide, holeWide * blockwide * 2 + setbackWide, 0.1f);
                else
                    cubecorner.transform.localScale = new Vector3(holeWide * blockwide * 2, holeWide * blockwide * 2, 0.1f);
                //cubecorner.transform.parent = objParent.transform;
                cubecorner.transform.parent = ramp_gameObject.transform;
                cubecorner.GetComponent<MeshRenderer>().material = m_Material_corner;
                cubecorner.isStatic = true;
            }

            if (!Method2Ramp || level % 2 == 0)
            {
                GameObject cubecorner = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubecorner.name = "4Ramp_corner_" + level + "_" + row + "_2";
                cubecorner.tag = "Ramp";
                cubecorner.transform.position = objParent.transform.position + new Vector3((base_size / 2 - holeDiag), height, -(base_size / 2 - holeDiag));
                if (setback)
                    cubecorner.transform.position += new Vector3(setbackWide, 0, -setbackWide);
                cubecorner.transform.localRotation = Quaternion.Euler(100.0f, 53.0f, 48.0f);
                if (setback)
                    cubecorner.transform.localScale = new Vector3(holeWide * blockwide * 2 + setbackWide, holeWide * blockwide * 2 + setbackWide, 0.1f);
                else 
                    cubecorner.transform.localScale = new Vector3(holeWide * blockwide * 2, holeWide * blockwide * 2, 0.1f);
                //cubecorner.transform.parent = objParent.transform;
                cubecorner.transform.parent = ramp_gameObject.transform;
                cubecorner.GetComponent<MeshRenderer>().material = m_Material_corner;
                cubecorner.isStatic = true;
            }

            if (minBaseSize4Ramps < base_size && (!Method2Ramp || level % 2 == 1))
            {
                GameObject cubecorner = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubecorner.name = "4Ramp_corner_" + level + "_" + row + "_3";
                cubecorner.tag = "Ramp";
                cubecorner.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - holeDiag), height, -(base_size / 2 - holeDiag));
                if (setback)
                    cubecorner.transform.position += new Vector3(-setbackWide, 0, -setbackWide);
                cubecorner.transform.localRotation = Quaternion.Euler(80.0f, -42.0f, -48.0f);
                if (setback)
                    cubecorner.transform.localScale = new Vector3(holeWide * blockwide * 2 + setbackWide, holeWide * blockwide * 2 + setbackWide, 0.1f);
                else
                    cubecorner.transform.localScale = new Vector3(holeWide * blockwide * 2, holeWide * blockwide * 2, 0.1f);
                //cubecorner.transform.parent = objParent.transform;
                cubecorner.transform.parent = ramp_gameObject.transform;
                cubecorner.GetComponent<MeshRenderer>().material = m_Material_corner;
                cubecorner.isStatic = true;
            }

            if (!Method2Ramp || level % 2 == 0)
            {
                GameObject cubecorner = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubecorner.name = "4Ramp_corner_" + level + "_" + row + "_4";
                cubecorner.tag = "Ramp";
                cubecorner.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - holeDiag), height, (base_size / 2 - holeDiag));
                if (setback)
                    cubecorner.transform.position += new Vector3(-setbackWide, 0, setbackWide);
                cubecorner.transform.localRotation = Quaternion.Euler(80.0f, 32.0f, 27.0f);
                if (setback)
                    cubecorner.transform.localScale = new Vector3(holeWide * blockwide * 2 + setbackWide, holeWide * blockwide * 2 + setbackWide, 0.1f);
                else
                    cubecorner.transform.localScale = new Vector3(holeWide * blockwide * 2, holeWide * blockwide * 2, 0.1f);
                //cubecorner.transform.parent = objParent.transform;
                cubecorner.transform.parent = ramp_gameObject.transform;
                cubecorner.GetComponent<MeshRenderer>().material = m_Material_corner;
                cubecorner.isStatic = true;
            }
        }

        // corner wall
        if (DrawWall)
        {
            float holeDiag = MathF.Sqrt(((holeWide + 1) * blockwide) * ((holeWide + 1) * blockwide));
            if (minBaseSize4Ramps < base_size && (!Method2Ramp || level % 2 == 1))
            {
                GameObject cubecorner_wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubecorner_wall.name = "4Ramp_cornerwall_" + level + "_" + row + "_1";
                cubecorner_wall.tag = "Ramp";
                cubecorner_wall.transform.position = objParent.transform.position + new Vector3((base_size / 2) - holeDiag, height + blockheight * holeHeight / 2, (base_size / 2) - holeDiag);
                cubecorner_wall.transform.localRotation = Quaternion.Euler(180.0f, 60.0f, 0.0f);
                cubecorner_wall.transform.localScale = new Vector3((holeWide + 1) * blockwide, blockheight * holeHeight, 0.1f);
                //cubecorner_wall.transform.parent = objParent.transform;
                cubecorner_wall.transform.parent = ramp_gameObject.transform;
                cubecorner_wall.GetComponent<MeshRenderer>().material = m_Material_corner;
                cubecorner_wall.isStatic = true;
            }

            if (!Method2Ramp || level % 2 == 0)
            {
                GameObject cubecorner_wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubecorner_wall.name = "4Ramp_cornerwall_" + level + "_" + row + "_2";
                cubecorner_wall.tag = "Ramp";
                cubecorner_wall.transform.position = objParent.transform.position + new Vector3((base_size / 2) - holeDiag, height + blockheight * holeHeight / 2, -(base_size / 2) + holeDiag);
                cubecorner_wall.transform.localRotation = Quaternion.Euler(0.0f, -30.0f, 0.0f);
                cubecorner_wall.transform.localScale = new Vector3((holeWide + 1) * blockwide, blockheight * holeHeight, 0.1f);
                //cubecorner_wall.transform.parent = objParent.transform;
                cubecorner_wall.transform.parent = ramp_gameObject.transform;
                cubecorner_wall.GetComponent<MeshRenderer>().material = m_Material_corner;
                cubecorner_wall.isStatic = true;
            }

            if (minBaseSize4Ramps < base_size &&  (!Method2Ramp || level % 2 == 1))
            {
                GameObject cubecorner_wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubecorner_wall.name = "4Ramp_cornerwall_" + level + "_" + row + "_3";
                cubecorner_wall.tag = "Ramp";
                cubecorner_wall.transform.position = objParent.transform.position + new Vector3(-(base_size / 2) + holeDiag, height + blockheight * holeHeight / 2, -(base_size / 2) + holeDiag);
                cubecorner_wall.transform.localRotation = Quaternion.Euler(0.0f, 60.0f, 90.0f);
                cubecorner_wall.transform.localScale = new Vector3((holeWide + 1) * blockwide, blockheight * holeHeight, 0.1f);
                //cubecorner_wall.transform.parent = objParent.transform;
                cubecorner_wall.transform.parent = ramp_gameObject.transform;
                cubecorner_wall.GetComponent<MeshRenderer>().material = m_Material_corner;
                cubecorner_wall.isStatic = true;
            }

            if (!Method2Ramp || level % 2 == 0)
            {
                GameObject cubecorner_wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cubecorner_wall.name = "4Ramp_cornerwall_" + level + "_" + row + "_4";
                cubecorner_wall.tag = "Ramp";
                cubecorner_wall.transform.position = objParent.transform.position + new Vector3(-(base_size / 2) + holeDiag, height + blockheight * holeHeight / 2, (base_size / 2) - holeDiag);
                cubecorner_wall.transform.localRotation = Quaternion.Euler(180.0f, -30.0f, 0.0f);
                cubecorner_wall.transform.localScale = new Vector3((holeWide + 1) * blockwide, blockheight * holeHeight, 0.1f);
                //cubecorner_wall.transform.parent = objParent.transform;
                cubecorner_wall.transform.parent = ramp_gameObject.transform;
                cubecorner_wall.GetComponent<MeshRenderer>().material = m_Material_corner;
                cubecorner_wall.isStatic = true;
            }
        }

        if (DrawWoodenCyl && !exportPyramidObj)
        {
            float angleInRadians = PyramidInclination * (MathF.PI / 180.0f);
            float baseWidth = (holeWide + 1.0f) * blockwide;
            float height_wood = baseWidth * MathF.Tan(angleInRadians);
            float hypotenuse_wood = baseWidth / MathF.Cos(angleInRadians) * 2 / 3;

            // wooden cylinder
            if (minBaseSize4Ramps < base_size &&  (!Method2Ramp || level % 2 == 1))
            {
                GameObject woodencyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                woodencyl.name = "Ramp_wooden_cylinder_" + level + "_" + row + "_1";
                woodencyl.transform.position = objParent.transform.position + new Vector3((base_size / 2) - (holeWide + 1) * blockwide / 2, height + hypotenuse_wood / 2, (base_size / 2) - (holeWide + 1) * blockwide / 2);
                woodencyl.transform.localRotation = Quaternion.Euler(-8.3f, -36.3f, 48.0f);
                woodencyl.transform.localScale = new Vector3(0.3f, hypotenuse_wood, 0.3f);
                //woodencyl.transform.parent = objParent.transform;
                woodencyl.transform.parent = ramp_gameObject.transform;
                woodencyl.GetComponent<MeshRenderer>().material = m_Material_wood;
                woodencyl.isStatic = true;
            }

            if (!Method2Ramp || level % 2 == 0)
            {
                GameObject woodencyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                woodencyl.name = "Ramp_wooden_cylinder_" + level + "_" + row + "_2";
                woodencyl.transform.position = objParent.transform.position + new Vector3((base_size / 2) - (holeWide + 1) * blockwide / 2, height + hypotenuse_wood / 2, -(base_size / 2 ) + (holeWide + 1) * blockwide / 2);
                woodencyl.transform.localRotation = Quaternion.Euler(45.0f, -35.0f, 7.0f);
                woodencyl.transform.localScale = new Vector3(0.3f, hypotenuse_wood, 0.3f);
                //woodencyl.transform.parent = objParent.transform;
                woodencyl.transform.parent = ramp_gameObject.transform;
                woodencyl.GetComponent<MeshRenderer>().material = m_Material_wood;
                woodencyl.isStatic = true;
            }

            if (minBaseSize4Ramps < base_size && (!Method2Ramp || level % 2 == 1))
            {
                GameObject woodencyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                woodencyl.name = "Ramp_wooden_cylinder_" + level + "_" + row + "_3";
                woodencyl.transform.position = objParent.transform.position + new Vector3(-(base_size / 2) + (holeWide + 1) * blockwide / 2, height + hypotenuse_wood / 2, -(base_size / 2) + (holeWide + 1) * blockwide / 2);
                woodencyl.transform.localRotation = Quaternion.Euler(45.0f, 14.0f, -23.0f);
                woodencyl.transform.localScale = new Vector3(0.3f, hypotenuse_wood, 0.3f);
                //woodencyl.transform.parent = objParent.transform;
                woodencyl.transform.parent = ramp_gameObject.transform;
                woodencyl.GetComponent<MeshRenderer>().material = m_Material_wood;
                woodencyl.isStatic = true;
            }

            if (!Method2Ramp || level % 2 == 0)
            {
                GameObject woodencyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                woodencyl.name = "Ramp_wooden_cylinder_" + level + "_" + row + "_4";
                woodencyl.transform.position = objParent.transform.position + new Vector3(-(base_size / 2)+ (holeWide + 1) * blockwide / 2, height + hypotenuse_wood / 2, (base_size / 2) - (holeWide + 1) * blockwide / 2);
                woodencyl.transform.localRotation = Quaternion.Euler(135.0f, -18.0f, 20.0f);
                woodencyl.transform.localScale = new Vector3(0.3f, hypotenuse_wood, 0.3f);
                //woodencyl.transform.parent = objParent.transform;
                woodencyl.transform.parent = ramp_gameObject.transform;
                woodencyl.GetComponent<MeshRenderer>().material = m_Material_wood;
                woodencyl.isStatic = true;
            }
        }

        GameObject workers_gameObject = new GameObject();
        workers_gameObject.name = "Team_" + level;
        workers_gameObject.transform.parent = iter_gameObject.transform;
        workers_gameObject.isStatic = true;
        if (Sequenced)
            workers_gameObject = objParent;

        // stone sled
        if (DrawEgyptians && stone_sled && height < Height * 0.9f && !exportPyramidObj)
        {
            if (minBaseSize4Ramps < base_size &&  (!Method2Ramp || level % 2 == 1))
            {
                GameObject stone_sled1 = Instantiate(stone_sled, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                stone_sled1.name = "stone_sled_" + level + "_" + row + "_1";
                stone_sled1.transform.position = objParent.transform.position + new Vector3((base_size / 2 - holeWide * blockwide / 2), height + 1.5f, (base_size / 2 - 2.5f * blockwide));
                stone_sled1.transform.localRotation = Quaternion.Euler(0.0f, 90.0f + RampInclination, RampInclination);
                //stone_sled1.transform.parent = objParent.transform;
                stone_sled1.transform.parent = workers_gameObject.transform;
                stone_sled1.isStatic = true;
                stone_sled1.transform.position = stone_sled1.transform.position + new Vector3(0, -0.8f, 0);
            }

            if (!Method2Ramp || level % 2 == 0)
            {
                GameObject stone_sled1 = Instantiate(stone_sled, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                stone_sled1.name = "stone_sled_" + level + "_" + row + "_2";
                stone_sled1.transform.position = objParent.transform.position + new Vector3((base_size / 2 - 2.5f * blockwide), height + 1.5f, -(base_size / 2 - holeWide * blockwide / 2));
                stone_sled1.transform.localRotation = Quaternion.Euler(0.0f, RampInclination, -RampInclination);
                //stone_sled1.transform.parent = objParent.transform;
                stone_sled1.transform.parent = workers_gameObject.transform;
                stone_sled1.isStatic = true;
                stone_sled1.transform.position = stone_sled1.transform.position + new Vector3(0, -0.8f, 0);
            }

            if (minBaseSize4Ramps < base_size &&  (!Method2Ramp || level % 2 == 1))
            {
                GameObject stone_sled1 = Instantiate(stone_sled, objParent.transform.position + new Vector3(0, 0, 0), Quaternion.identity);
                stone_sled1.name = "stone_sled_" + level + "_" + row + "_3";
                stone_sled1.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - holeWide * blockwide / 2), height + 1.5f, -(base_size / 2 - 2.5f * blockwide));
                stone_sled1.transform.localRotation = Quaternion.Euler(0.0f, 90.0f+ RampInclination, -RampInclination);
                //stone_sled1.transform.parent = objParent.transform;
                stone_sled1.transform.parent = workers_gameObject.transform;
                stone_sled1.isStatic = true;
                stone_sled1.transform.position = stone_sled1.transform.position + new Vector3(0, -0.8f, 0);
            }

            if (!Method2Ramp || level % 2 == 0)
            {
                GameObject stone_sled1 = Instantiate(stone_sled, new Vector3(0, 0, 0), Quaternion.identity);
                stone_sled1.name = "stone_sled_" + level + "_" + row + "_4";
                stone_sled1.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - 2.5f * blockwide), height + 1.5f, (base_size / 2 - holeWide * blockwide / 2));
                stone_sled1.transform.localRotation = Quaternion.Euler(0.0f, RampInclination, RampInclination);
                //stone_sled1.transform.parent = objParent.transform;
                stone_sled1.transform.parent = workers_gameObject.transform;
                stone_sled1.isStatic = true;
                stone_sled1.transform.position = stone_sled1.transform.position + new Vector3(0, -0.8f, 0);
            }
        }

        // egyptians
        if (DrawEgyptians && Egyptian_body && height < Height * 0.9f && !exportPyramidObj)
        {
            for (int i = 0; i < 12; i++)
            {
                // left hand
                if (minBaseSize4Ramps < base_size &&  (!Method2Ramp || level % 2 == 1))
                {
                    GameObject Egyptian = Instantiate(Egyptian_body, new Vector3(0, 0, 0), Quaternion.identity);
                    Egyptian.name = "Egyptian_left_" + level + "_" + row + "_" + i + "_1";
                    Egyptian.transform.position = objParent.transform.position + new Vector3((base_size / 2 - (1.25f + 0.1f * i) - holeWide * blockwide / 2), height + 3.5f + 0.16f * i, (base_size / 2 - (4.5f + i) * blockwide));
                    Egyptian.transform.localRotation = Quaternion.Euler(RampInclination, RampInclination + 180f, 0.0f);                    
                    //Egyptian.transform.parent = objParent.transform;
                    Egyptian.transform.parent = workers_gameObject.transform;
                    Egyptian.isStatic = true;
                    Egyptian.transform.position = Egyptian.transform.position + new Vector3(0, -2.8f, 0);
                }

                if (!Method2Ramp || level % 2 == 0)
                {
                    GameObject Egyptian = Instantiate(Egyptian_body, new Vector3(0, 0, 0), Quaternion.identity);
                    Egyptian.name = "Egyptian_left_" + level + "_" + row + "_" + i + "_2";
                    Egyptian.transform.position = objParent.transform.position + new Vector3((base_size / 2 - (4.5f + i) * blockwide), height + 3.5f + 0.16f * i, -(base_size / 2 - (1.25f + 0.1f * i) - holeWide * blockwide / 2));
                    Egyptian.transform.localRotation = Quaternion.Euler(RampInclination, 90.0f+ RampInclination + 180f, 0.0f);
                    //Egyptian.transform.parent = objParent.transform;
                    Egyptian.transform.parent = workers_gameObject.transform;
                    Egyptian.isStatic = true;
                    Egyptian.transform.position = Egyptian.transform.position + new Vector3(0, -2.8f, 0);
                }

                if (minBaseSize4Ramps < base_size && (!Method2Ramp || level % 2 == 1))
                {
                    GameObject Egyptian = Instantiate(Egyptian_body, new Vector3(0, 0, 0), Quaternion.identity);
                    Egyptian.name = "Egyptian_left_" + level + "_" + row + "_" + i + "_3";
                    Egyptian.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - (1.25f + 0.1f * i) - holeWide * blockwide / 2), height + 3.5f + 0.16f * i, -(base_size / 2 - (4.5f + i) * blockwide));
                    Egyptian.transform.localRotation = Quaternion.Euler(RampInclination, 180.0f+ RampInclination + 180f, 0.0f);
                    //Egyptian.transform.parent = objParent.transform;
                    Egyptian.transform.parent = workers_gameObject.transform;
                    Egyptian.isStatic = true;
                    Egyptian.transform.position = Egyptian.transform.position + new Vector3(0, -2.8f, 0);
                }

                if (!Method2Ramp || level % 2 == 0)
                {
                    GameObject Egyptian = Instantiate(Egyptian_body, new Vector3(0, 0, 0), Quaternion.identity);
                    Egyptian.name = "Egyptian_left_" + level + "_" + row + "_" + i + "_4";
                    Egyptian.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - (4.5f + i) * blockwide), height + 3.5f + 0.16f * i, (base_size / 2 - (1.25f + 0.1f * i) - holeWide * blockwide / 2));
                    Egyptian.transform.localRotation = Quaternion.Euler(RampInclination, -90.0f+ RampInclination + 180f, 0.0f);
                    //Egyptian.transform.parent = objParent.transform;
                    Egyptian.transform.parent = workers_gameObject.transform;
                    Egyptian.isStatic = true;
                    Egyptian.transform.position = Egyptian.transform.position + new Vector3(0, -2.8f, 0);
                }

                // right hand
                if (minBaseSize4Ramps < base_size && (!Method2Ramp || level % 2 == 1))
                {
                    GameObject Egyptian2 = Instantiate(Egyptian_body, new Vector3(0, 0, 0), Quaternion.identity);
                    Egyptian2.name = "Egyptian_right_" + level + "_" + row + "_" + i + "_1";
                    Egyptian2.transform.position = objParent.transform.position + new Vector3((base_size / 2 + (0.75f - 0.1f * i) - holeWide * blockwide / 2), height + 3.5f + 0.16f * i, (base_size / 2 - (4.5f + i) * blockwide));
                    Egyptian2.transform.localRotation = Quaternion.Euler(RampInclination, RampInclination + 180f, 0.0f);
                    Egyptian2.transform.position -= new Vector3(0.25f, 0, 0);
                    //Egyptian2.transform.parent = objParent.transform;
                    Egyptian2.transform.parent = workers_gameObject.transform;
                    Egyptian2.isStatic = true;
                    Egyptian2.transform.position = Egyptian2.transform.position + new Vector3(0, -2.8f, 0);
                }

                if (!Method2Ramp || level % 2 == 0)
                {
                    GameObject Egyptian2 = Instantiate(Egyptian_body, new Vector3(0, 0, 0), Quaternion.identity);
                    Egyptian2.name = "Egyptian_right_" + level + "_" + row + "_" + i + "_2";
                    Egyptian2.transform.position = objParent.transform.position + new Vector3((base_size / 2 - (4.5f + i) * blockwide), height + 3.5f + 0.16f * i, -(base_size / 2 + (0.75f - 0.1f * i) - holeWide * blockwide / 2));
                    Egyptian2.transform.localRotation = Quaternion.Euler(RampInclination, 90.0f+ RampInclination + 180f, 0.0f);
                    Egyptian2.transform.position -= new Vector3(0, 0, -0.25f);
                    //Egyptian2.transform.parent = objParent.transform;
                    Egyptian2.transform.parent = workers_gameObject.transform;
                    Egyptian2.isStatic = true;
                    Egyptian2.transform.position = Egyptian2.transform.position + new Vector3(0, -2.8f, 0);
                }

                if (minBaseSize4Ramps < base_size && (!Method2Ramp || level % 2 == 1))
                {
                    GameObject Egyptian2 = Instantiate(Egyptian_body, new Vector3(0, 0, 0), Quaternion.identity);
                    Egyptian2.name = "Egyptian_right_" + level + "_" + row + "_" + i + "_3";
                    Egyptian2.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 + (0.75f - 0.1f * i) - holeWide * blockwide / 2), height + 3.5f + 0.16f * i, -(base_size / 2 - (4.5f + i) * blockwide));
                    Egyptian2.transform.localRotation = Quaternion.Euler(RampInclination, 180.0f+ RampInclination + 180f, 0.0f);
                    Egyptian2.transform.position -= new Vector3(-0.25f, 0, 0);
                    //Egyptian2.transform.parent = objParent.transform;
                    Egyptian2.transform.parent = workers_gameObject.transform;
                    Egyptian2.isStatic = true;
                    Egyptian2.transform.position = Egyptian2.transform.position + new Vector3(0, -2.8f, 0);
                }

                if (!Method2Ramp || level % 2 == 0)
                {
                    GameObject Egyptian2 = Instantiate(Egyptian_body, new Vector3(0, 0, 0), Quaternion.identity);
                    Egyptian2.name = "Egyptian_right_" + level + "_" + row + "_" + i + "_4";
                    Egyptian2.transform.position = objParent.transform.position + new Vector3(-(base_size / 2 - (4.5f + i) * blockwide), height + 3.5f + 0.16f * i, (base_size / 2 + (0.75f - 0.1f * i) - holeWide * blockwide / 2));
                    Egyptian2.transform.localRotation = Quaternion.Euler(RampInclination, -90.0f+ RampInclination + 180f, 0.0f);
                    Egyptian2.transform.position -= new Vector3(0, 0, 0.25f);
                    //Egyptian2.transform.parent = objParent.transform;
                    Egyptian2.transform.parent = workers_gameObject.transform;
                    Egyptian2.isStatic = true;
                    Egyptian2.transform.position = Egyptian2.transform.position + new Vector3(0, -2.8f, 0);
                }
            }
        }

        // only at level 0 if 8 ramps
        if (level == 0 && Method8Ramp && DrawUntilRow && row < 21 && minBaseSize8Ramps < base_size)
        {
            // Middle Ramp 1
            GameObject cube = Instantiate(cube1);
            //cube.transform.parent = objParent.transform;
            cube.transform.parent = ramp_gameObject.transform;
            cube.name = "Middle_4Ramp_" + level + "_" + row + "_1";
            cube.transform.position += new Vector3(0, 0, -base_size / 2);

            cube = Instantiate(cube2);
            //cube.transform.parent = objParent.transform;
            cube.transform.parent = ramp_gameObject.transform;
            cube.name = "Middle_4Ramp_" + level + "_" + row + "_2";
            cube.transform.position += new Vector3(-base_size / 2, 0, 0);

            cube = Instantiate(cube3);
            //cube.transform.parent = objParent.transform;
            cube.transform.parent = ramp_gameObject.transform;
            cube.name = "Middle_4Ramp_" + level + "_" + row + "_3";
            cube.transform.position += new Vector3(0, 0, base_size / 2);

            cube = Instantiate(cube4);
            //cube.transform.parent = objParent.transform;
            cube.transform.parent = ramp_gameObject.transform;
            cube.name = "Middle_4Ramp_" + level + "_" + row + "_4";
            cube.transform.position += new Vector3(base_size / 2, 0, 0);

            // ramp floor
            if (DrawFloor)
            {
                cubefloor = Instantiate(cubefloor1);
                //cubefloor.transform.parent = objParent.transform;
                cubefloor.transform.parent = ramp_gameObject.transform;
                cubefloor.name = "Middle_4Ramp_floor_" + level + "_" + row + "_1";
                cubefloor.tag = "Ramp";
                cubefloor.transform.position += new Vector3(0, 0, -base_size / 2);

                cubefloor = Instantiate(cubefloor2);
                //cubefloor.transform.parent = objParent.transform;
                cubefloor.transform.parent = ramp_gameObject.transform;
                cubefloor.name = "Middle_4Ramp_floor_" + level + "_" + row + "_2";
                cubefloor.tag = "Ramp";
                cubefloor.transform.position += new Vector3(-base_size / 2, 0, 0);

                cubefloor = Instantiate(cubefloor3);
                //cubefloor.transform.parent = objParent.transform;
                cubefloor.transform.parent = ramp_gameObject.transform;
                cubefloor.name = "Middle_4Ramp_floor_" + level + "_" + row + "_3";
                cubefloor.tag = "Ramp";
                cubefloor.transform.position += new Vector3(0, 0, base_size / 2);

                cubefloor = Instantiate(cubefloor4);
                //cubefloor.transform.parent = objParent.transform;
                cubefloor.transform.parent = ramp_gameObject.transform;
                cubefloor.name = "Middle_4Ramp_floor_" + level + "_" + row + "_4";
                cubefloor.tag = "Ramp";
                cubefloor.transform.position += new Vector3(base_size / 2, 0, 0);
            }

            // ramp wall
            if (DrawWall)
            {
                cubewall = Instantiate(cubewall1);
                //cubewall.transform.parent = objParent.transform;
                cubewall.transform.parent = ramp_gameObject.transform;
                cubewall.name = "Middle_4Ramp_wall_" + level + "_" + row + "_1";
                cubewall.tag = "Ramp";
                cubewall.transform.position += new Vector3(0, 0, -base_size / 2);

                cubewall = Instantiate(cubewall2);
                //cubewall.transform.parent = objParent.transform;
                cubewall.transform.parent = ramp_gameObject.transform;
                cubewall.name = "Middle_4Ramp_wall_" + level + "_" + row + "_2";
                cubewall.tag = "Ramp";
                cubewall.transform.position += new Vector3(-base_size / 2, 0, 0);

                cubewall = Instantiate(cubewall3);
                //cubewall.transform.parent = objParent.transform;
                cubewall.transform.parent = ramp_gameObject.transform;
                cubewall.name = "Middle_4Ramp_wall_" + level + "_" + row + "_3";
                cubewall.tag = "Ramp";
                cubewall.transform.position += new Vector3(0, 0, base_size / 2);

                cubewall = Instantiate(cubewall4);
                //cubewall.transform.parent = objParent.transform;
                cubewall.transform.parent = ramp_gameObject.transform;
                cubewall.name = "Middle_4Ramp_wall_" + level + "_" + row + "_4";
                cubewall.tag = "Ramp";
                cubewall.transform.position += new Vector3(base_size / 2, 0, 0);
            }

            if (level == 0 && Method16Ramp && DrawUntilRow && row < 11 && minBaseSize16Ramps < base_size)
            {
                // Middle Ramp 16
                cube = Instantiate(cube1);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.name = "Middle_8Ramp_" + level + "_" + row + "_1";
                cube.transform.position += new Vector3(0, 0, -base_size * 3 / 4);

                cube = Instantiate(cube1);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.name = "Middle_8Ramp_" + level + "_" + row + "_2";
                cube.transform.position += new Vector3(0, 0, -base_size / 4);

                cube = Instantiate(cube2);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.name = "Middle_8Ramp_" + level + "_" + row + "_3";
                cube.transform.position += new Vector3(-base_size * 3 / 4, 0, 0);

                cube = Instantiate(cube2);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.name = "Middle_8Ramp_" + level + "_" + row + "_4";
                cube.transform.position += new Vector3(-base_size / 4, 0, 0);

                cube = Instantiate(cube3);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.name = "Middle_8Ramp_" + level + "_" + row + "_5";
                cube.transform.position += new Vector3(0, 0, base_size * 3 / 4);

                cube = Instantiate(cube3);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.name = "Middle_8Ramp_" + level + "_" + row + "_6";
                cube.transform.position += new Vector3(0, 0, base_size / 4);

                cube = Instantiate(cube4);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.name = "Middle_8Ramp_" + level + "_" + row + "_7";
                cube.transform.position += new Vector3(base_size * 3/ 4, 0, 0);

                cube = Instantiate(cube4);
                //cube.transform.parent = objParent.transform;
                cube.transform.parent = ramp_gameObject.transform;
                cube.name = "Middle_8Ramp_" + level + "_" + row + "_8";
                cube.transform.position += new Vector3(base_size / 4, 0, 0);

                if (DrawFloor)
                {
                    cubefloor = Instantiate(cubefloor1);
                    //cubefloor.transform.parent = objParent.transform;
                    cubefloor.transform.parent = ramp_gameObject.transform;
                    cubefloor.name = "Middle_8Ramp_floor_" + level + "_" + row + "_1";
                    cubefloor.tag = "Ramp";
                    cubefloor.transform.position += new Vector3(0, 0, -base_size * 3 / 4);

                    cubefloor = Instantiate(cubefloor1);
                    //cubefloor.transform.parent = objParent.transform;
                    cubefloor.transform.parent = ramp_gameObject.transform;
                    cubefloor.name = "Middle_8Ramp_floor_" + level + "_" + row + "_2";
                    cubefloor.tag = "Ramp";
                    cubefloor.transform.position += new Vector3(0, 0, -base_size / 4);

                    cubefloor = Instantiate(cubefloor2);
                    //cubefloor.transform.parent = objParent.transform;
                    cubefloor.transform.parent = ramp_gameObject.transform;
                    cubefloor.name = "Middle_8Ramp_floor_" + level + "_" + row + "_3";
                    cubefloor.tag = "Ramp";
                    cubefloor.transform.position += new Vector3(-base_size * 3 / 4, 0, 0);

                    cubefloor = Instantiate(cubefloor2);
                    //cubefloor.transform.parent = objParent.transform;
                    cubefloor.transform.parent = ramp_gameObject.transform;
                    cubefloor.name = "Middle_8Ramp_floor_" + level + "_" + row + "_4";
                    cubefloor.tag = "Ramp";
                    cubefloor.transform.position += new Vector3(-base_size / 4, 0, 0);

                    cubefloor = Instantiate(cubefloor3);
                    //cubefloor.transform.parent = objParent.transform;
                    cubefloor.transform.parent = ramp_gameObject.transform;
                    cubefloor.name = "Middle_8Ramp_floor_" + level + "_" + row + "_5";
                    cubefloor.tag = "Ramp";
                    cubefloor.transform.position += new Vector3(0, 0, base_size * 3 / 4);

                    cubefloor = Instantiate(cubefloor3);
                    //cubefloor.transform.parent = objParent.transform;
                    cubefloor.transform.parent = ramp_gameObject.transform;
                    cubefloor.name = "Middle_8Ramp_floor_" + level + "_" + row + "_6";
                    cubefloor.tag = "Ramp";
                    cubefloor.transform.position += new Vector3(0, 0, base_size / 4);

                    cubefloor = Instantiate(cubefloor4);
                    //cubefloor.transform.parent = objParent.transform;
                    cubefloor.transform.parent = ramp_gameObject.transform;
                    cubefloor.name = "Middle_8Ramp_floor_" + level + "_" + row + "_7";
                    cubefloor.tag = "Ramp";
                    cubefloor.transform.position += new Vector3(base_size * 3 / 4, 0, 0);

                    cubefloor = Instantiate(cubefloor4);
                    //cubefloor.transform.parent = objParent.transform;
                    cubefloor.transform.parent = ramp_gameObject.transform;
                    cubefloor.name = "Middle_8Ramp_floor_" + level + "_" + row + "_8";
                    cubefloor.tag = "Ramp";
                    cubefloor.transform.position += new Vector3(base_size / 4, 0, 0);
                }

                // ramp wall
                if (DrawWall)
                {
                    cubewall = Instantiate(cubewall1);
                    //cubewall.transform.parent = objParent.transform;
                    cubewall.transform.parent = ramp_gameObject.transform;
                    cubewall.name = "Middle_8Ramp_wall_" + level + "_" + row + "_1";
                    cubewall.tag = "Ramp";
                    cubewall.transform.position += new Vector3(0, 0, -base_size * 3 / 4);

                    cubewall = Instantiate(cubewall1);
                    //cubewall.transform.parent = objParent.transform;
                    cubewall.transform.parent = ramp_gameObject.transform;
                    cubewall.name = "Middle_8Ramp_wall_" + level + "_" + row + "_2";
                    cubewall.tag = "Ramp";
                    cubewall.transform.position += new Vector3(0, 0, -base_size / 4);

                    cubewall = Instantiate(cubewall2);
                    //cubewall.transform.parent = objParent.transform;
                    cubewall.transform.parent = ramp_gameObject.transform;
                    cubewall.name = "Middle_8Ramp_wall_" + level + "_" + row + "_3";
                    cubewall.tag = "Ramp";
                    cubewall.transform.position += new Vector3(-base_size * 3 / 4, 0, 0);

                    cubewall = Instantiate(cubewall2);
                    //cubewall.transform.parent = objParent.transform;
                    cubewall.transform.parent = ramp_gameObject.transform;
                    cubewall.name = "Middle_8Ramp_wall_" + level + "_" + row + "_4";
                    cubewall.tag = "Ramp";
                    cubewall.transform.position += new Vector3(-base_size / 4, 0, 0);

                    cubewall = Instantiate(cubewall3);
                    //cubewall.transform.parent = objParent.transform;
                    cubewall.transform.parent = ramp_gameObject.transform;
                    cubewall.name = "Middle_8Ramp_wall_" + level + "_" + row + "_5";
                    cubewall.tag = "Ramp";
                    cubewall.transform.position += new Vector3(0, 0, base_size * 3 / 4);

                    cubewall = Instantiate(cubewall3);
                    //cubewall.transform.parent = objParent.transform;
                    cubewall.transform.parent = ramp_gameObject.transform;
                    cubewall.name = "Middle_8Ramp_wall_" + level + "_" + row + "_6";
                    cubewall.tag = "Ramp";
                    cubewall.transform.position += new Vector3(0, 0, base_size / 4);

                    cubewall = Instantiate(cubewall4);
                    //cubewall.transform.parent = objParent.transform;
                    cubewall.transform.parent = ramp_gameObject.transform;
                    cubewall.name = "Middle_8Ramp_wall_" + level + "_" + row + "_7";
                    cubewall.tag = "Ramp";
                    cubewall.transform.position += new Vector3(base_size * 3 / 4, 0, 0);

                    cubewall = Instantiate(cubewall4);
                    //cubewall.transform.parent = objParent.transform;
                    cubewall.transform.parent = ramp_gameObject.transform;
                    cubewall.name = "Middle_8Ramp_wall_" + level + "_" + row + "_8";
                    cubewall.tag = "Ramp";
                    cubewall.transform.position += new Vector3(base_size / 4, 0, 0);
                }
            }
        }
    }

    private IEnumerator ExportObj()
    {
        yield return new WaitForSeconds(1.0f);

        string exportPath = Path.Combine(Application.persistentDataPath, exportSubFolder);
        string fileName = outputFileName;

        ObjExporter.ExportGameObjectToObj(objParent, exportPath, fileName, exportCombineMeshes);
        Debug.Log($"Exportado a: {Path.Combine(exportPath, fileName + ".obj")}");
        Debug.Log("Para ver la carpeta: En Unity Editor, haz clic derecho en este script y selecciona 'Open Export Folder'.");
    }

    /// <summary>
    /// Delete the existing pyramid from the scene if it exists.
    /// </summary>
    public void ClearPyramid(bool all)
    {
        // delete previous row
        if (!all && DrawOnlyRow)
        {
            // Loop optimized for the 'true' case
            for (int i = objParent.transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = objParent.transform.GetChild(i).gameObject;
                if (child.TryGetComponent(out BoxCollider bc) && bc.isTrigger)
                {
                    GameObject.Destroy(child);
                }
            }
        }
        else
        {
            // Loop optimized for the 'false' case
            for (int i = objParent.transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = objParent.transform.GetChild(i).gameObject;
                GameObject.Destroy(child);
            }
        }
        // Also clear the list of detected blocks when creating a new pyramid
        DetectedDeletedBlocks.Clear();
    }

    /// <summary>
    /// Restaura los valores de los parámetros a sus valores por defecto.
    /// </summary>
    public void ResetValues()
    {
        rampMethod = RampMethodType.Integrated;
        selectedPyramid = PyramidType.Default;
        BaseSize = 230;
        Height = 147; // 147 is the height of the pyramid of Khufu
        PyramidInclination = 51.84f;
        RampInclination = 7;
        blockheight = 0.71f;
        blockwide = 1.27f;
        PathWide = 0;
        PathSeparation = 0;
        holeHeight = 3;
        holeWide = 3;
        blockSeparation = 0.01f; // separation between blocks
        massBlock = 2267.96f;
        EmbankmentVolume = 0f;
        PyramidVolume = 0f;
        // Reset Spurred secondary ramp measurements.
        spiralOutside = 0;
        spurredPhysical = spurredAdded = null;
        // Reset new variables to their defaults
        holeHeight = 3;
        holeWide = 3;        
        Method2Ramp = false;
        Method4Ramp = false;
        MethodInsideRamp = false;
        Method8Ramp = false;
        Method16Ramp = false;
        DrawUntilRow = false;
        DrawOnlyRow = false;
        DrawCasing = false;
        DrawRow = 0;
        DrawBlocks = 1;
        DeletedBlocks = 0;
        deletedBlockIds.Clear();
        DrawWall = true;
        DrawFloor = true;
        DrawWoodenCyl = true;
        DrawEgyptians = true;
        DrawGranite = true;
        DrawAll = false;
        showRamps = true;
        halfPyramid = false;
        setback = false;
        StraightRampFace = RampPositionFace.NorthFace;
        DrawPyramidInterior = false;
        DrawPyramidInteriorTransparent = true;
        SetBackStraightRamp = false;
        percentageStraightRampPosition = 0.0f;
        MaxHeightStraightRamp = 10000;
        StraightRampInclination = 7;
        useStraightRampInclination = false;
        StraightRampYawAngle = 0;
        heightChangeRampConf = 10000;
        holeHeight2 = 4;
        holeWide2 = 2;
        holeWideStraightRamp = 3;

        HeightCornerInitialRamp = 0.0f;
        HeightCornerInitialRamp2 = 0.0f;
        HeightCornerInitialRamp3 = 0.0f;
        HeightCornerInitialRamp4 = 0.0f;

        PyramidVolume = 0f;
        EmbankmentVolume = 0f;
        Decomisioning = false;
        AnimateDecommissioning = false;
        DecommissioningTimeLapse = 0.1f;
        DecommissioningStep = 0.05f;               
        SideSlopeAngle = 30.0f;
        spiralRampSeparation = 2;
        internalRampStraightRampHigh = 40.0f;
        pyramidTransparency = 0.25f;

        showInfoGranite = false;        
        numberOfGranite10tons = 6;
        numberOfLimestone40tons = 24;
        numberOfGranite50tons = 0;
        numberOfGranite60tons = 0;
        numberOfGranite70tons = 45;
        numberOfGranite80tons = 0;
        startCourseKingsChamber = 60;
        endCourseKingsChamber = 85;
        endCourseGableteKingsChamber = 96;
        forcePerPullerNewtons = 250.0f;
        mezzanineRampAngleDegrees = 3.0f;
        mezzanineFrictionCoef = 0.2f;
        horizontalTransferDistanceMeters = 10.0f;
        setupTimePerCourseHours = 2.0f;
        setupTimePerCourseGroups = 6;
        pullingSpeedRampMetersPerSecond = 0.15f;
        pullingSpeedTerraceMetersPerSecond = 0.20f;
        useCapstan = true;
        frictionCoefCapstan = 0.3f;
        capstanWrapAngleRadians = Mathf.PI;
        totalGraniteMoveTimeWorkingYears = 0;

        useStephenMassLimits = false;
        stephenCoefficient = 108000f;
        stephenExponent = -0.788f;
        feasibleInitialStraightRampMaxMass = 8000f;
        feasiblePlatformMaxMass = 2000f;
        feasibleSecondarySpiralMaxMass = 6000f;
        bufferMin = 5.0f;
        teamBufferFactor = 0.20f;
        stephenFeasibleTransitionHeight = 71.0f;
        stephenLanesBelowTransition = 2;
        stephenLanesAboveTransition = 1;

        lehnerInitialSlope = 6.6f;
        lehnerWestSlope = 7.3f;
        lehnerMidSlope = 12.0f;
        lehnerFinalSlope = 18.65f;

        Debug.Log("Properties reset to default values.");
    }

    public void onChangePyramidType()
    {
        // If the selected option is not 'Default', update the dimensions.
        if (selectedPyramid != PyramidType.Default)
        {
            switch (selectedPyramid)
            {
                case PyramidType.Khufu:
                    BaseSize = 230.36f;
                    Height = 146.50f;
                    PyramidInclination = 51.84f;
                    blockheight = 0.71f;
                    break;

                case PyramidType.Khafre:
                    BaseSize = 215.25f;
                    Height = 143.50f;
                    PyramidInclination = 53.13f;
                    blockheight = 0.70f;
                    break;

                case PyramidType.Menkaure:
                    BaseSize = 108.5f;
                    Height = 65.5f;
                    PyramidInclination = 51.34f;
                    blockheight = 0.65f;
                    break;

                case PyramidType.Bent_bottom:
                    BaseSize = 188.0f;
                    Height = 47f; // Total height of the pyramid.
                    PyramidInclination = 54.5f;
                    blockheight = 0.66f; // An average value.
                    break;

                case PyramidType.Bent_top:
                    BaseSize = 124.5f;
                    Height = 58f; // Total height of the pyramid.
                    PyramidInclination = 43.3f;
                    blockheight = 0.66f; // An average value.
                    break;

                case PyramidType.Red:
                    BaseSize = 220.0f;
                    Height = 104.4f;
                    PyramidInclination = 43.3f;
                    blockheight = 0.6f;
                    break;
            }
        }
    }

    /// <summary>
    /// Sets the visibility of all MeshRenderers in the children of the PyramidInterior GameObject.
    /// </summary>
    /// <param name="isVisible">True to make them visible, false to hide them.</param>
    public void SetInteriorVisibility(bool isVisible)
    {
        if (PyramidInterior == null)
            return;
        
        // Get all MeshRenderer components in the children, including the parent itself.
        MeshRenderer[] renderers = PyramidInterior.GetComponentsInChildren<MeshRenderer>(true);

        foreach (MeshRenderer renderer in renderers)
        {
            renderer.enabled = isVisible;
        }        
    }

    /// <summary>
    /// Asynchronously destroys the detected blocks in steps.
    /// </summary>
    private IEnumerator DecommissionCoroutine()
    {
        Debug.Log($"Starting decommissioning animation for {DetectedDeletedBlocks.Count} blocks...");
        //if (progressBar) progressBar.Show("Decommissioning...");

        int totalBlocksToDecommission = DetectedDeletedBlocks.Count;
        int batchSize = Mathf.Max(1, Mathf.CeilToInt(totalBlocksToDecommission * DecommissioningStep)); // 5% per step
        int blocksProcessed = 0;

        for (int i = 0; i < totalBlocksToDecommission; i++)
        {
            GameObject block = DetectedDeletedBlocks[i];
            if (block != null) // Check if the block hasn't been destroyed already
            {
                block.tag = "Untagged"; // Remove tag to avoid re-detection
                block.SetActive(true);
            }

            blocksProcessed++;

            // After processing a batch, update progress and wait.
            if (blocksProcessed % batchSize == 0 || i == totalBlocksToDecommission - 1)
            {
                float progress = (float)(i + 1) / totalBlocksToDecommission;
                //if (progressBar) progressBar.SetProgress(progress, $"Decommissioning... ({i + 1}/{totalBlocksToDecommission})");

                yield return new WaitForSeconds(DecommissioningTimeLapse);
            }
        }

        //if (progressBar) progressBar.Hide();
        Debug.Log("Decommissioning animation finished.");
        DetectedDeletedBlocks.Clear(); // Clean up the list after animation
    }

    /// <summary>
    /// Adds a GameObject to the list of blocks detected for deletion.
    /// This is called by the DeleteObject script before the object is destroyed.
    /// </summary>
    /// <param name="blockToAdd">The GameObject that was detected.</param>
    public void AddDetectedBlock(GameObject blockToAdd)
    {
        if (blockToAdd == null) return;

        // Use BinarySearch with our custom comparer to find the correct insertion index.
        int index = DetectedDeletedBlocks.BinarySearch(blockToAdd, yComparer);

        // If BinarySearch returns a negative number, it's the bitwise complement
        // of the index of the next element that is larger than the object.
        if (index < 0)
        {
            index = ~index;
        }

        DetectedDeletedBlocks.Insert(index, blockToAdd);
    }

    // Shared axis clipping for ramp layers and landing supports.
    private static void ClipAxis(float position, float direction,
        float radius, ref float lower, ref float upper)
    {
        if (Mathf.Abs(direction) < 0.000001f)
        {
            if (Mathf.Abs(position) > radius)
                lower = upper;

            return;
        }

        float a = (-radius - position) / direction;
        float b = (radius - position) / direction;

        lower = Mathf.Max(lower, Mathf.Min(a, b));
        upper = Mathf.Min(upper, Mathf.Max(a, b));
    }

    // EMB16D: Measure the exclusive transfer support volume.
    private void MeasureLehnerSupport(Mesh mesh, Vector3 start)
    {
        const int n = 64;

        Vector3 origin = objParent.transform.position;

        Bounds box = mesh.bounds;
        float top = start.y + box.max.y;
        box.center += origin + start;

        // Select only potentially intersecting ramp layers.
        var layers = spurredLayers
            .Where(x => x.box.Intersects(box))
            .ToArray();

        var spans = new List<(float lo, float hi)>();

        Vector3[] v = mesh.vertices;
        int[] tri = mesh.triangles;

        double gross = 0;
        double exterior = 0;
        double overlap = 0;

        // Integrate vertical columns over the bottom triangles.
        for (int t = 0; t < tri.Length; t += 3)
        {
            Vector3 a = start + v[tri[t]];
            Vector3 b = start + v[tri[t + 1]];
            Vector3 c = start + v[tri[t + 2]];

            // Skip the horizontal top surface.
            if (a.y >= top && b.y >= top && c.y >= top)
                continue;

            // Ignore vertical faces with zero projected area.
            double area = 0.5 * Mathf.Abs(
                Vector3.Cross(b - a, c - a).y);

            if (area < 1e-8)
                continue;

            // Integrate the original triangular prism.
            gross += area * (top - (a.y + b.y + c.y) / 3.0);

            double da = area / (n * n);

            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    // Sample equal-area subtriangle centroids.
                    float u = (i + 1f / 3f) / n;
                    float w = (j + 1f / 3f) / n;

                    if (i + j >= n)
                    {
                        u = 1f - u;
                        w = 1f - w;
                    }

                    Vector3 p = a + (b - a) * u + (c - a) * w;

                    // Remove material inside the pyramid.
                    float face = (BaseSize * 0.5f -
                        Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)))
                        * pyramid_inclination_tg;

                    float low = Mathf.Max(p.y, face);

                    if (low >= top)
                        continue;

                    exterior += da * (top - low);

                    // Intersect the exterior column with existing layers.
                    spans.Clear();
                    p.y = 0f;

                    foreach (var layer in layers)
                    {
                        Vector3 q = layer.inv.MultiplyPoint3x4(origin + p);
                        Vector3 dir = layer.inv.MultiplyVector(Vector3.up);

                        float lo = low;
                        float hi = top;

                        for (int k = 0; k < 3 && hi > lo; k++)
                            ClipAxis(q[k], dir[k], 0.5f, ref lo, ref hi);

                        if (hi > lo)
                            spans.Add((lo, hi));
                    }

                    // Merge occupied intervals to prevent double counting.
                    spans.Sort((x, y) => x.lo.CompareTo(y.lo));

                    foreach (var span in spans)
                    {
                        overlap += da * Mathf.Max(0f,
                            span.hi - Mathf.Max(low, span.lo));

                        // Assign only the unoccupied vertical interval.
                        LhRange(lhPhys, 5, low, span.lo,
                            da * (span.lo - low));

                        low = Mathf.Max(low, span.hi);
                    }

                    // Include the remaining free interval below the platform.
                    LhRange(lhPhys, 5, low, top,
                        da * (top - low));
                }
        }

        // Add only material not already counted in the ramp layers.
        double added = exterior - overlap;

        // Complete the transfer support at the Straight handover.
        if (lhBuild != null)
            lhBuild[5, Mathf.RoundToInt(start.y / blockheight) - 1]
                = added;

        spiralGrossVolume += gross;
        lehnerOverlap += overlap;
        spiralNetVolume += added;

        EmbankmentVolume = (float)spiralNetVolume;

        string msg =
            $"EMB16D support: gross={gross:F2}, " +
            $"intrusion={gross - exterior:F2}, " +
            $"outside={exterior:F2}, " +
            $"overlap={overlap:F2}, " +
            $"added={added:F2} m3";

        Debug.Log(msg);
        writer?.WriteLine(msg);
    }

    /// <summary>
    /// Calculate and draw a straight ramp from the last row drawn to the ground, correctly oriented.
    /// </summary>
    private void DrawStraightRamp(bool prepareSpurredPath = false)
    {
        float RampInclination = this.RampInclination;
        if (useStraightRampInclination && (rampMethod == RampMethodType.Internal || rampMethod == RampMethodType.Feasible || rampMethod == RampMethodType.Spurred || rampMethod == RampMethodType.Lehner))
            RampInclination = StraightRampInclination;

        if (RampInclination <= 0)
        {
            Debug.LogError("The ramp slope must be greater than 0.");
            return;
        }

        int DrawRow = this.DrawRow;
        if (!DrawUntilRow)
            DrawRow = MaxHeightStraightRamp > 0 ? Mathf.FloorToInt(MaxHeightStraightRamp / blockheight) : DrawRow;

        CalculateMetricsAtRow(DrawRow, out float startHeight, out float totalSetback);

        if (startHeight > MaxHeightStraightRamp)
        {
            float ratio = MaxHeightStraightRamp / startHeight;
            startHeight = MaxHeightStraightRamp;
            totalSetback *= ratio;
        }

        // LH5: Match the straight ramp to the actual first wrap height.
        bool alignLehner = rampMethod == RampMethodType.Lehner &&
            optionRamp == 1 && lehnerCorner.y > 0f;

        if (alignLehner)
        {
            startHeight = lehnerCorner.y;
            totalSetback = startHeight /
                Mathf.Tan(PyramidInclination * Mathf.Deg2Rad);
        }

        // Use the configured straight ramp inclination for Feasible transport.
        float rampInclinationRad = RampInclination * Mathf.Deg2Rad;
        float rampLength = startHeight / Mathf.Sin(rampInclinationRad);
        float horizontalProjection = startHeight / Mathf.Tan(rampInclinationRad);

        float yawRad = StraightRampYawAngle * Mathf.Deg2Rad;
        float cosYaw = Mathf.Cos(yawRad);
        float sinYaw = Mathf.Sin(yawRad);

        Vector3 startPosition = Vector3.zero;
        Vector3 endPosition = Vector3.zero;
        Quaternion rampRotation = Quaternion.identity;

        // Use the same ramp offsets as the transport calculations.
        GetStraightRampOffsets(totalSetback, out float faceOffset, out float lateralOffset);

        switch (StraightRampFace)
        {
            case RampPositionFace.NorthFace:
                startPosition = new Vector3(lateralOffset, startHeight, faceOffset);
                endPosition = new Vector3(lateralOffset + sinYaw * horizontalProjection, 0, startPosition.z + cosYaw * horizontalProjection);
                rampRotation = Quaternion.Euler(0, StraightRampYawAngle, 0) * Quaternion.Euler(RampInclination, 0, 0);
                break;
            case RampPositionFace.SouthFace:
                startPosition = new Vector3(-lateralOffset, startHeight, -faceOffset);
                endPosition = new Vector3(-lateralOffset - sinYaw * horizontalProjection, 0, startPosition.z - cosYaw * horizontalProjection);
                rampRotation = Quaternion.Euler(0, StraightRampYawAngle, 0) * Quaternion.Euler(-RampInclination, 0, 0);
                break;
            case RampPositionFace.EastFace:
                startPosition = new Vector3(faceOffset, startHeight, lateralOffset);
                endPosition = new Vector3(startPosition.x + cosYaw * horizontalProjection, 0, lateralOffset - sinYaw * horizontalProjection);
                rampRotation = Quaternion.Euler(0, StraightRampYawAngle, 0) * Quaternion.Euler(0, 90, 0) * Quaternion.Euler(RampInclination, 0, 0);
                break;
            case RampPositionFace.WestFace:
                startPosition = new Vector3(-faceOffset, startHeight, -lateralOffset);
                endPosition = new Vector3(startPosition.x - cosYaw * horizontalProjection, 0, -lateralOffset + sinYaw * horizontalProjection);
                rampRotation = Quaternion.Euler(0, StraightRampYawAngle, 0) * Quaternion.Euler(0, -90, 0) * Quaternion.Euler(RampInclination, 0, 0);
                break;
        }

        // LH5D: Translate the final straight ramp without changing its slope.
        if (alignLehner)
        {
            endPosition += lehnerApproach - startPosition;
            startPosition = lehnerApproach;
        }

        // Calculate the path without creating temporary GameObjects.
        if (prepareSpurredPath)
        {
            BuildSpurredPath(
                (startPosition + endPosition) * 0.5f,
                rampRotation);

            return;
        }

        GameObject rampObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rampObj.name = "StraightRamp";
        if (objParent != null)
        {
            rampObj.transform.SetParent(objParent.transform);
        }
        rampObj.isStatic = true;

        rampObj.transform.position = (startPosition + endPosition) / 2;
        rampObj.transform.localScale = new Vector3(holeWideStraightRamp * blockwide, 0.25f, rampLength);
        rampObj.transform.rotation = rampRotation;

        // EMB16D: Preserve the support mesh until all ramp layers exist.
        Mesh lehnerSupport = null;

        if (alignLehner)
        {
            // Put the walking surface on the transport axis.
            rampObj.transform.position += objParent.transform.position
                - rampObj.transform.up * (0.5f * rampObj.transform.localScale.y);

            // Connect the straight approach to the first wrapping corner.
            if (showRamps && DrawFloor && lehnerTransfer > 0.001f)
            {
                // LH5D: Match both ramp widths and endpoint orientations.
                Vector3 across = rampRotation * Vector3.right
                    * (holeWideStraightRamp * blockwide * 0.5f);

                Vector3 exitAcross = Vector3.Cross(lehnerExit, Vector3.up)
                    * (holeWide * blockwide * 0.5f);

                // Build a tapered landing and its underlying support.
                void MakeLanding(string id, bool fill)
                {
                    GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    part.name = id;
                    part.transform.SetParent(objParent.transform, false);
                    part.transform.localPosition = startPosition;

                    Mesh mesh = part.GetComponent<MeshFilter>().mesh;
                    Vector3[] vertices = mesh.vertices;

                    for (int j = 0; j < vertices.Length; j++)
                    {
                        Vector3 v = vertices[j];

                        // Match the straight and wrapping ramp edges.
                        Vector3 pt = v.z > 0f
                            ? startPosition + Mathf.Sign(v.x) * across
                            : lehnerCorner + Mathf.Sign(v.x) * exitAcross;

                        if (!fill)
                        {
                            // Keep the walking surface horizontal.
                            pt.y -= v.y < 0f ? 0.25f : 0f;
                        }
                        else if (v.y > 0f)
                        {
                            // Start the support below the walking surface.
                            pt.y -= 0.25f;
                        }
                        else
                        {
                            // Extend the support into the actual pyramid face.
                            pt.y = Mathf.Clamp(
                                (BaseSize * 0.5f -
                                Mathf.Max(Mathf.Abs(pt.x), Mathf.Abs(pt.z)))
                                * pyramid_inclination_tg - blockheight,
                                0f, startHeight - 0.25f);
                        }

                        vertices[j] = pt - startPosition;
                    }

                    mesh.vertices = vertices;
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();

                    // Store only the underlying support mesh.
                    if (fill)
                        lehnerSupport = mesh;

                    // Replace the original cube collision geometry.
                    part.GetComponent<BoxCollider>().enabled = false;
                    part.AddComponent<MeshCollider>().sharedMesh = mesh;

                    Material mat = fill ? m_Material_adobe : m_Material_floor;

                    part.GetComponent<Renderer>().sharedMaterial =
                        mat ? mat : m_Material;
                }

                MakeLanding("Lehner_Transfer", false);
                MakeLanding("Lehner_Support", true);
            }
        }

        if (m_Material_floor)
            rampObj.GetComponent<MeshRenderer>().material = m_Material_floor;

        if (SetBackStraightRamp)
        {
            Vector3 volumeOffset = Vector3.zero;
            switch (StraightRampFace)
            {
                case RampPositionFace.NorthFace:
                    volumeOffset = new Vector3(sinYaw * rampLength, 0, cosYaw * rampLength);
                    break;
                case RampPositionFace.SouthFace:
                    volumeOffset = new Vector3(-sinYaw * rampLength, 0, -cosYaw * rampLength);
                    break;
                case RampPositionFace.EastFace:
                    volumeOffset = new Vector3(cosYaw * rampLength, 0, -sinYaw * rampLength);
                    break;
                case RampPositionFace.WestFace:
                    volumeOffset = new Vector3(-cosYaw * rampLength, 0, sinYaw * rampLength);
                    break;
            }

            if (startHeight < MaxHeightStraightRamp)
            {
                GameObject rampVolumeObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rampVolumeObj.name = "StraightRamp_Volume";
                if (objParent != null)
                {
                    rampVolumeObj.transform.SetParent(objParent.transform);
                }
                rampVolumeObj.isStatic = true;

                if (rampMethod == RampMethodType.Straight)
                {
                    // Align the cutting volume with the underside of the ramp.
                    float rampThickness = rampObj.transform.localScale.y;

                    rampVolumeObj.transform.position = rampObj.transform.position
                        + rampObj.transform.up * ((startHeight - rampThickness) * 0.5f);

                    // Remove only the blocks intersecting or lying above the ramp.
                    rampVolumeObj.transform.localScale = new Vector3(
                        holeWideStraightRamp * blockwide, startHeight, rampLength);
                }
                else
                {
                    // Preserve the original cutting volume for other ramp methods.
                    rampVolumeObj.transform.position = (startPosition + endPosition) / 2 + volumeOffset / 2;
                    rampVolumeObj.transform.localScale = new Vector3(holeWideStraightRamp * blockwide, startHeight * 3, rampLength * 2);
                }
                rampVolumeObj.transform.rotation = rampRotation;
                rampVolumeObj.AddComponent<DeleteObject>();                
                rampVolumeObj.GetComponent<DeleteObject>().CommonGameObject = objParent;
                rampVolumeObj.GetComponent<DeleteObject>().generatePyramid = this;
                rampVolumeObj.GetComponent<MeshRenderer>().enabled = false;
                rampVolumeObj.GetComponent<BoxCollider>().isTrigger = true;
            }
        }

        // Initialize the independent Spurred volume analysis.
        bool auditSpurred = exportSpurredEmbankment &&
            UseIndependentSpurredSpiral() &&
            showRamps && DrawFloor;

        if (auditSpurred)
        {
            spurredVolumes.Clear();
            spurredLayers.Clear();
            EmbankmentVolume = 0f;
        }

        DrawSteppedEmbankment(rampObj, true);

        // EMB16D: Measure after all five embankments are available.
        if (lehnerSupport != null && spiralEmbankmentCount == 5)
        {
            MeasureLehnerSupport(lehnerSupport, startPosition);

            // Export after all overlap corrections are complete.
            if (lhPhys != null)
            {
                try
                {
                    ExportSpurredStraight(startPosition.y);
                }
                catch (Exception ex)
                {
                    Debug.LogError("[EMB16E] " + ex.Message);
                }
            }
        }

        // Export the clipped straight embankment before adding the spiral.
        if (exportFeasibleEmbankment &&
            rampMethod == RampMethodType.Feasible &&
            optionRamp == 1 && !DrawOnlyRow && !DrawUntilTurn)
        {
            try
            {
                ExportFeasibleStraight(startHeight, RampInclination,
                    rampObj.transform.localScale.x, EmbankmentVolume,
                    rampObj.transform.localScale.y * 0.5);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("EMB11A.2: " + ex.Message);
            }
        }

        // Start the spiral from the actual straight ramp surface.
        if (UseIndependentSpurredSpiral() && showRamps && DrawFloor)
            DrawSpurredSpiral();

        // Export after all independent spiral segments are complete.
        if (auditSpurred)
        {
            try
            {
                // Reset the dismantling schedule before exporting both ramps.
                spurredRemoval.Clear();

                ExportSpurredVolumes();

                // Export the physical and incremental straight ramp volumes.
                ExportSpurredStraight(startHeight);

                // Export the eight secondary ramp segments.
                ExportSpurredSpiral();

                // Export the reverse construction sequence.
                ExportSpurredRemoval();            
            }
            catch (Exception ex)
            {
                Debug.LogWarning("EMB12A: " + ex.Message);
            }
        }

        // Estimate the leveling fill beneath the internal Arnold ramp.
        // Assumes constant course heights and a centered, unrotated ramp.
        if (rampMethod == RampMethodType.Straight && SetBackStraightRamp &&
            Mathf.Approximately(StraightRampYawAngle, 0f) &&
            Mathf.Approximately(percentageStraightRampPosition, 0f) &&
            !useKhufuCourseHeights && !useKhafreCourseHeights)
        {
            float tanRamp = Mathf.Tan(rampInclinationRad);
            float tanPyramid = Mathf.Tan(PyramidInclination * Mathf.Deg2Rad);
            float halfThickness = rampObj.transform.localScale.y * 0.5f;

            // Calculate the internal horizontal length at the ramp underside.
            float startX = faceOffset - halfThickness * Mathf.Sin(rampInclinationRad);
            float startY = startHeight - halfThickness * Mathf.Cos(rampInclinationRad);

            if (tanPyramid > tanRamp)
            {
                float internalLength = Mathf.Clamp(
                    (BaseSize * 0.5f - startX - startY / tanPyramid)
                    / (1f - tanRamp / tanPyramid),
                    0f, horizontalProjection);

                // Estimate the mean gap above the stepped stone surface.
                float meanGap = 0.5f * (blockheight + blockwide * tanRamp);
                float fillVolume = internalLength * rampObj.transform.localScale.x * meanGap;

                Debug.Log($"Arnold internal leveling fill: {fillVolume:N2} m³");
                Debug.Log($"Arnold total auxiliary volume: {EmbankmentVolume + fillVolume:N2} m³");

                // EMB8A: Compare continuous and stepped exterior volumes.
                double angle = RampInclination * Math.PI / 180.0;

                double sn = Math.Sin(angle);
                double cs = Math.Cos(angle);

                double side = 1.0 /
                    Math.Tan(SideSlopeAngle * Math.PI / 180.0);

                double width = rampObj.transform.localScale.x;

                // Horizontal distance beyond the pyramid footprint.
                double reach = Math.Max(0.0,
                    faceOffset + (double)horizontalProjection
                    - BaseSize * 0.5);

                // Maximum depth perpendicular to the inclined surface.
                double depth = reach * sn;

                // Exterior length along the inclined surface.
                double span = reach / (cs - sn / tanPyramid);

                // Continuous exterior volume with uniform side slopes.
                double smooth = span * depth *
                    (width / 2.0 + side * depth / 3.0);

                double stepped = 0.0;
                double boxed = 0.0;

                // Reconstruct the exterior layers mathematically.
                for (int i = 1; i <= DrawRow + 1 && depth > 0; i++)
                {
                    double d0 = (i - 1) * (double)blockheight;

                    if (d0 >= depth)
                        break;

                    double d1 = i * (double)blockheight;
                    double end = Math.Min(d1, depth);

                    // Width at the lower boundary of the layer.
                    double w = width + 2.0 * side * d1;

                    // Available exterior lengths at both boundaries.
                    double l0 = span * (1.0 - d0 / depth);
                    double l1 = span * (1.0 - end / depth);

                    // Stepped width with exact longitudinal clipping.
                    stepped += w * (end - d0) * (l0 + l1) * 0.5;

                    // Rectangular layer after conservative clipping.
                    boxed += w * (end - d0) * l1;
                }

                // Compare mathematical and graphical measurements.
                Debug.Log($"EMB8A: smooth={smooth:F2}, stepped={stepped:F2}, " +
                    $"boxed={boxed:F2}, drawn={EmbankmentVolume:F2} m3");

                // EMB8B: Export the exterior Arnold embankment.
                if (exportStraightEmbankment && DrawUntilRow && !DrawOnlyRow &&
                    !DrawUntilTurn && !halfPyramid && maxBlocks <= 0 &&
                    startHeight < MaxHeightStraightRamp && SideSlopeAngle > 0f &&
                    SideSlopeAngle <= 90f)
                {
                    try
                    {
                        ExportArnoldEmbankment(tanRamp, tanPyramid, sn, cs,
                                side, width, reach, smooth, startY, internalLength, meanGap);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("EMB8B: " + ex.Message);
                    }
                }
            }
        }
    }

    // Build Stephen's triangular secondary ramp embankment.
    private void DrawFeasibleSpiralEmbankment(GameObject rampSurface,
        double fromY, double toY)
    {
        Transform t = rampSurface.transform;

        float width = t.localScale.z;
        float length = t.localScale.x;
        float tanPyramid = Mathf.Tan(PyramidInclination * Mathf.Deg2Rad);

        if (width <= 0f || blockheight <= 0f || tanPyramid <= 0f)
            return;

        // Calculate the vertical depth from the pyramid face.
        float totalDepth = width * tanPyramid;
        float cosSlope = Vector3.Dot(t.up, Vector3.up);

        if (cosSlope <= 0.001f)
            return;

        // Exclude the existing ramp floor thickness.
        float floorDepth = t.localScale.y / cosSlope;
        float remainingDepth = totalDepth - floorDepth;

        if (remainingDepth <= 0f)
            return;

        GameObject parent = new GameObject(
            "Feasible_Embankment_" + rampSurface.name);

        parent.transform.SetParent(t.parent, false);

        // Determine the outward direction of the ramp.
        Vector3 radial = t.position - objParent.transform.position;
        radial.y = 0f;

        Vector3 outward = Vector3.Dot(t.forward, radial) >= 0f
            ? t.forward
            : -t.forward;

        Vector3 bottomCentre =
            t.position - t.up * (t.localScale.y * 0.5f);

        float depth = 0f;
        int index = 0;

        while (depth < remainingDepth - 0.0001f)
        {
            float layerHeight = Mathf.Min(
                blockheight, remainingDepth - depth);

            float middleDepth = depth + layerHeight * 0.5f;

            // Reduce the width towards the pyramid face.
            float layerWidth = width
                - (floorDepth + middleDepth) / tanPyramid;

            if (layerWidth <= 0f)
                break;

            GameObject layer =
                GameObject.CreatePrimitive(PrimitiveType.Cube);

            layer.name = "Feasible_Layer_" + index;
            layer.transform.SetParent(parent.transform, false);

            layer.transform.rotation = t.rotation;

            layer.transform.localScale = new Vector3(
                length, layerHeight * cosSlope, layerWidth);

            // Accumulate the gross volume of each secondary embankment layer.
            spiralGrossVolume += (double)length
                * layerHeight * cosSlope * layerWidth;

            // Keep the outer wall approximately vertical.
            layer.transform.position = bottomCentre
                - Vector3.up * middleDepth
                + outward * ((width - layerWidth) * 0.5f);

            if (m_Material_adobe)
                layer.GetComponent<MeshRenderer>().material = m_Material_adobe;
            else if (m_Material)
                layer.GetComponent<MeshRenderer>().material = m_Material;

            layer.isStatic = true;

            // Exclude the portion of the layer inside the pyramid.
            spiralNetVolume += CalculateSpiralExteriorVolume(layer, fromY, toY);

            depth += layerHeight;
            index++;
        }

        // Count each completed secondary ramp segment once.
        spiralEmbankmentCount++;

        Debug.Log($"Feasible spiral embankment: {rampSurface.name}, " +
            $"Width: {width:F2} m, Depth: {totalDepth:F3} m, " +
            $"Length: {length:F2} m, Layers: {index}");
    }

    #region EMB8B - Arnold exterior embankment

    private void ExportArnoldEmbankment(
        float tanRamp, float tanPyramid,
        double sn, double cs, double side,
        double width, double reach, double smooth,
        double deckHigh, double insideRun, double gap)
    {
        // Maximum physical elevation of the exterior fill.
        double factor = sn / (cs - sn / tanPyramid);
        double peak = reach * factor;

        // EMB8C: Internal ramp and leveling geometry.
        double deckLow = deckHigh - insideRun * tanRamp;

        double keep = Mathf.Clamp(
            arnoldRetainedFillPercent, 0f, 100f) / 100.0;

        double fillSum = 0;
        double supportSum = 0;

        // Geometric volume beneath the internal ramp and above elevation z.
        double Above(double z)
        {
            double u = Math.Max(0, deckHigh - z);
            double l = Math.Max(0, deckLow - z);

            return width * (u * u - l * l) / (2.0 * tanRamp);
        }

        // EMB8D: Validate physical transport parameters.
        if (!(embankmentDensity > 0f) || float.IsInfinity(embankmentDensity) ||
            !(frictionCoef >= 0f) || float.IsInfinity(frictionCoef))
            throw new InvalidOperationException(
                "EMB8D: invalid density or friction.");

        // Mass and mechanical work conversion factors.
        double tonnesPerM3 = embankmentDensity / 1000.0;
        double gravityFactor = (double)embankmentDensity * g / 1e6;
        double frictionRatio = frictionCoef * cs / sn;

        double fillMomentSum = 0;

        // First moment of the leveling material above elevation z.
        double LevelMomentAbove(double z)
        {
            double u = Math.Max(0, deckHigh - z);
            double l = Math.Max(0, deckLow - z);

            double ug = Math.Max(0, u - gap);
            double lg = Math.Max(0, l - gap);

            return z * (Above(z) - Above(z + gap)) +
                width * (u * u * u - l * l * l
                - ug * ug * ug + lg * lg * lg)
                / (6.0 * tanRamp);
        }

        // Export mass, gravity, friction and total mechanical work.
        string Energy(double volume, double volumeSum,
            double m4, double m4Sum)
        {
            double gravity = m4 * gravityFactor;
            double friction = gravity * frictionRatio;

            double workSum = m4Sum * gravityFactor
                * (1 + frictionRatio);

            return FormattableString.Invariant(
                $";{volume * tonnesPerM3:F6};{volumeSum * tonnesPerM3:F6};{gravity:F6};{friction:F6};{gravity + friction:F6};{workSum:F6}");
        }

        // Horizontal exterior cross-sectional area.
        double Area(double z)
        {
            if (z >= peak) return 0;

            double run = reach - z / factor;

            return run * (width + side * sn * run);
        }

        // Preserve the original simulation filename suffix.
        string name = Path.GetFileNameWithoutExtension(csvrowname);

        const string prefix = "pyramid_row";

        string suffix = name.StartsWith(
            prefix, StringComparison.OrdinalIgnoreCase)
            ? name.Substring(prefix.Length)
            : "_" + name;

        string path = Path.GetFullPath(Path.Combine(dir,
            "pyramid_embankment" + suffix + ".csv"));

        // Protect existing simulation logs.
        foreach (string original in new[]
            { txtname, csvrowname, csvitername, csvheadway, csvGraniteName })
        {
            if (!string.IsNullOrEmpty(original) &&
                string.Equals(path,
                    Path.GetFullPath(Path.Combine(dir, original)),
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException(
                    "Output conflicts with an existing log.");
            }
        }

        // Match the original Unity course accumulation.
        float height = 0f;
        float setback = 0f;

        double sum = 0;
        double sumMoment = 0;
        double built = 0;

        // Validate all measurements before writing the CSV.
        var lines = new List<string>();

        lines.Add(
            "Row;Lower (m);Upper (m);Thickness (m);" +
            "Theoretical (m3);Exterior (m3);Cumulative (m3);" +
            "Share (%);Cumulative (%);Mean height (m);" +
            "Moment (m4);Cumulative moment (m4);" +
            "Added fill (m3);Cumulative added fill (m3);" +
            "Leveling (m3);Cumulative leveling (m3);" +
            "Support estimate (m3);Cumulative support estimate (m3);" +
            "Retained leveling (m3);Removable leveling (m3);" +
            "Auxiliary (m3);Removable (m3);" +
            "Leveling moment (m4);Cumulative leveling moment (m4);" +
            "Exterior mass (t);Cumulative exterior mass (t);" +
            "Exterior gravity (MJ);Exterior friction (MJ);" +
            "Exterior work (MJ);Cumulative exterior work (MJ);" +
            "Leveling mass (t);Cumulative leveling mass (t);" +
            "Leveling gravity (MJ);Leveling friction (MJ);" +
            "Leveling work (MJ);Cumulative leveling work (MJ);" +
            "Auxiliary mass (t);Cumulative auxiliary mass (t);" +
            "Auxiliary gravity (MJ);Auxiliary friction (MJ);" +
            "Auxiliary work (MJ);Cumulative auxiliary work (MJ)");

        for (int i = 0; i <= DrawRow; i++)
        {
            double lo = height;
            float dz = GetBlockHeightForRow(i);

            height += dz;
            setback += dz / tanPyramid;

            // Limit physical integration to the exterior fill.
            double hi = Math.Min(height, peak);
            double mid = (lo + hi) / 2;

            double q = Math.Max(0, hi - lo) / 6;

            // Simpson integration of volume and first moment.
            double a = Area(lo);
            double b = 4 * Area(mid);
            double c = Area(hi);

            double v = q * (a + b + c);

            double moment = q *
                (lo * a + mid * b + hi * c);

            sum += v;
            sumMoment += moment;

            // Reconstruct the ramp position at this construction stage.
            GetStraightRampOffsets(setback, out float face, out _);

            double r = Math.Max(0,
                face + (double)(float)((double)height / tanRamp)
                - BaseSize * 0.5);

            // Continuous exterior volume required at this stage.
            double stage = factor * r * r *
                (width / 2 + side * sn * r / 3);

            // Incremental construction volume.
            double added = stage - built;
            built = stage;

            double pct = smooth > 0 ? 100 / smooth : 0;

            // Leave mean elevation empty when no fill exists.
            string mean = v > 0
                ? FormattableString.Invariant(
                    $"{moment / v:F6}")
                : "";

            // EMB8C: Estimate permanent structural support.
            double support = Above(lo + gap) - Above(height + gap);

            // Separate the leveling layer from the structural support.
            double fill = Math.Max(0,
                Above(lo) - Above(height) - support);

            // Avoid numerical residuals below the leveling layer.
            if (height <= deckLow - gap)
                fill = 0;

            // Accumulate physical volumes.
            fillSum += fill;
            supportSum += support;

            // Separate retained and removable leveling material.
            double retained = fill * keep;
            double removable = fill - retained;

            // Exclude structural stone from all auxiliary quantities.
            string tail = FormattableString.Invariant(
                $";{fill:F6};{fillSum:F6};{support:F6};{supportSum:F6};{retained:F6};{removable:F6};{v + fill:F6};{v + removable:F6}");

            // EMB8D: Calculate the physical leveling moment by course.
            double fillMoment = fill > 0
                ? LevelMomentAbove(lo) - LevelMomentAbove(height)
                : 0;

            fillMomentSum += fillMoment;

            // Export leveling moments.
            tail += FormattableString.Invariant(
                $";{fillMoment:F6};{fillMomentSum:F6}");

            // Exterior embankment transport.
            tail += Energy(v, sum, moment, sumMoment);

            // Internal leveling transport, including retained material.
            tail += Energy(fill, fillSum, fillMoment, fillMomentSum);

            // Combined auxiliary transport, excluding structural stone.
            tail += Energy(v + fill, sum + fillSum,
                moment + fillMoment, sumMoment + fillMomentSum);

            lines.Add(FormattableString.Invariant(
                $"{i};{lo:F6};{height:F6};{dz:F6};{v:F6};{v:F6};{sum:F6};{v * pct:F6};{sum * pct:F6};{mean};{moment:F6};{sumMoment:F6};{added:F6};{built:F6}{tail}"));
        }

        // Verify both distributions against EMB8A.
        double tolerance = Math.Max(1e-6, smooth * 1e-9);

        if (Math.Abs(sum - smooth) > tolerance ||
            Math.Abs(built - smooth) > tolerance)
        {
            throw new InvalidOperationException(
                $"Volume mismatch. CSV not updated. " +
                $"Reference={smooth:F9}, " +
                $"Physical={sum:F9}, " +
                $"Constructive={built:F9}, " +
                $"PhysicalDelta={sum - smooth:F9}, " +
                $"ConstructiveDelta={built - smooth:F9}, " +
                $"Tolerance={tolerance:F9}, " +
                $"Peak={peak:F9}");
        }

        // EMB8C: Validate internal volume conservation.
        double expectedFill = Above(0) - Above(gap);

        if (Math.Abs(fillSum - expectedFill) > 1e-6 ||
            Math.Abs(supportSum - Above(gap)) > 1e-6)
        {
            throw new InvalidOperationException(
                "EMB8C: internal volume mismatch.");
        }

        // EMB8D: Validate the accumulated leveling moment.
        if (Math.Abs(fillMomentSum - LevelMomentAbove(0)) > 1e-6)
        {
            throw new InvalidOperationException(
                "EMB8D: leveling moment mismatch.");
        }

        // Write the CSV only after all validations have passed.
        File.WriteAllLines(path, lines);

        // Report auxiliary mechanical work separately.
        double energyFactor = gravityFactor * (1 + frictionRatio);

        Debug.Log($"EMB8D: exterior={sumMoment * energyFactor:F3}, " +
            $"leveling={fillMomentSum * energyFactor:F3}, " +
            $"total={(sumMoment + fillMomentSum) * energyFactor:F3} MJ");

        Debug.Log($"EMB8B: peak={peak:F4}, physical={sum:F6}, built={built:F6}");

        // EMB8C: Report auxiliary and permanent volumes separately.
        Debug.Log($"EMB8C: leveling={fillSum:F3}, supportEstimate={supportSum:F3}, " +
            $"auxiliary={sum + fillSum:F3}, removable={sum + fillSum * (1 - keep):F3} m3");
    }

    #endregion

    /// <summary>
    /// Creates a stepped embankment under the ramp surface, layer by layer.
    /// </summary>
    private void DrawSteppedEmbankment(GameObject rampSurface, bool rampX,
        double fromY = 0, double toY = 0)
    {
        // Use a triangular embankment for Stephen's secondary ramp.
        if (rampMethod == RampMethodType.Feasible &&
            optionRamp == 1 && !rampX)
        {
            // Clip construction stages to the actual Feasible spiral limits.
            DrawFeasibleSpiralEmbankment(rampSurface,
                Math.Max(fromY, MinHeightSpiralRamp),
                Math.Min(toY, maxHeightFeasibleSpiralRamp));
            return;
        }

        if (SideSlopeAngle <= 0 || SideSlopeAngle >= 180) return;

        int DrawRow = this.DrawRow;
        // EMB16B: Size each wrap independently of the straight approach.
        bool lehnerWrap = rampMethod == RampMethodType.Lehner &&
            optionRamp == 1 && !rampX && toY > fromY && blockheight > 0f &&
            !(selectedPyramid == PyramidType.Khufu && useKhufuCourseHeights) &&
            !(selectedPyramid == PyramidType.Khafre && useKhafreCourseHeights);

        if (lehnerWrap)
        {
            // Convert the upper elevation to depth along the floor normal.
            float vertical = rampSurface.transform.up.y;

            if (vertical <= 0.0001f) return;

            float depth = (float)toY / vertical
                - rampSurface.transform.localScale.y;

            DrawRow = Mathf.CeilToInt(depth / blockheight) - 1;

            if (DrawRow < 0) return;
        }
        else if (!DrawUntilRow)
            DrawRow = MaxHeightStraightRamp > 0 ? Mathf.FloorToInt(MaxHeightStraightRamp / blockheight) : DrawRow;

        // Get initial metrics from the top ramp surface
        CalculateMetricsAtRow(DrawRow, out float startHeight, out _);        
        float currentYPosition = startHeight;
        float currentWidth = rampSurface.transform.localScale.x;
        if (!rampX)
            currentWidth = rampSurface.transform.localScale.z;

        // Accumulate the actual stepped embankment volumes.
        double grossLayerVolume = 0.0;
        double netLayerVolume = 0.0;
        // EMB16C: Preserve the overlap before processing this segment.
        double overlapBefore = lehnerOverlap;

        // Measure the existing Spurred geometry independently.
        bool measureSpurred = exportSpurredEmbankment &&
            UseIndependentSpurredSpiral() &&
            showRamps && DrawFloor;

        double drawn = 0;

        // Preserve the analytical calculation for other ramp methods.
        // Calculate the analytical volume only for the Feasible straight ramp.
        // Measure the exterior volume using the actual clipped layers.
        bool measureStraight = rampMethod == RampMethodType.Straight ||
            (rampMethod == RampMethodType.Feasible && rampX);

        // Preserve analytical calculations for other ramp methods.
        // EMB16A: Measure Lehner using the generated stepped layers.
        bool measureLehner = rampMethod == RampMethodType.Lehner &&
            optionRamp == 1 && showRamps && DrawFloor;

        if (rampMethod == RampMethodType.Spurred && !measureSpurred)
        {
            CalculateEmbankmentVolume();
            Debug.Log($"Calculated Embankment Volume: {EmbankmentVolume:N2} m³");
            // Avoid division by zero before the pyramid volume is available.
            if (PyramidVolume > 0f)
                Debug.Log($"Embankment volume relative to pyramid volume: {EmbankmentVolume * 100f / PyramidVolume:N2} %");
        }

        // Create a parent for the embankment layers to keep the hierarchy clean.
        // It shares the same orientation as the ramp surface.
        GameObject embankmentParent = new GameObject("StraightRamp_Embankment");
        if (objParent != null) embankmentParent.transform.SetParent(objParent.transform);
        embankmentParent.transform.position = rampSurface.transform.position;
        embankmentParent.transform.rotation = rampSurface.transform.rotation;

        // EMB16B: Track the actual generated support depth.
        int measuredLayers = 0;
        float measuredDepth = 0f;

        // Loop from the course just below the ramp's start down to the ground (row 0)
        for (int row = DrawRow; row >= 0; row--)
        {
            float courseHeight = GetBlockHeightForRow(row);
            if (courseHeight <= 0) continue;

            // Use absolute value of tangent to safely handle angles > 90° as valid outward slopes
            float tanAngle = Mathf.Tan(SideSlopeAngle * Mathf.Deg2Rad);
            if (Mathf.Abs(tanAngle) < 0.0001f) continue;

            float stepExpansion = courseHeight / Mathf.Abs(tanAngle);
            float newWidth = currentWidth + (2 * stepExpansion);

            // Create the new layer as a simple cube
            GameObject layer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            layer.name = $"Embankment_Layer_{row}";
            layer.isStatic = true;
            layer.transform.SetParent(embankmentParent.transform, false); // Set parent without changing world position yet
            if (m_Material_adobe)
                layer.GetComponent<MeshRenderer>().material = m_Material_adobe;
            else
                if (m_Material)
                    layer.GetComponent<MeshRenderer>().material = m_Material;

            // Set its scale in its local space
            if (rampX)
                layer.transform.localScale = new Vector3(newWidth, courseHeight, rampSurface.transform.localScale.z);
            else
                layer.transform.localScale = new Vector3(rampSurface.transform.localScale.x, courseHeight, newWidth);

            // Position it relative to the embankment parent.
            // The center of this new layer must be aligned under the main ramp's center.
            float middleOfCurrentLayerY = currentYPosition - (courseHeight / 2);
            float downwardOffset = startHeight - middleOfCurrentLayerY;

            // Start the secondary embankment below the ramp floor.
            if (lehnerWrap || (!rampX && UseIndependentSpurredSpiral()))
                downwardOffset += rampSurface.transform.localScale.y * 0.5f;

            layer.transform.localPosition = new Vector3(0, -downwardOffset, 0);

            AdjustToMinHeight(layer, 0f);

            if (!layer.activeSelf)
            {
                Destroy(layer); 
                break;          
            }

            // Stop when the entire secondary layer is inside the pyramid.
            if (lehnerWrap || (!rampX && UseIndependentSpurredSpiral()))
            {
                Transform t = layer.transform;
                bool fullyInside = true;

                for (int x = -1; x <= 1 && fullyInside; x += 2)
                    for (int y = -1; y <= 1 && fullyInside; y += 2)
                        for (int z = -1; z <= 1 && fullyInside; z += 2)
                        {
                            Vector3 p = t.TransformPoint(
                                new Vector3(x * 0.5f, y * 0.5f, z * 0.5f))
                                - objParent.transform.position;

                            float radius = BaseSize * 0.5f
                                - p.y / pyramid_inclination_tg;

                            if (p.y < 0f || p.y > Height ||
                                Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > radius)
                                fullyInside = false;
                        }

                if (fullyInside)
                {
                    layer.SetActive(false);
                    Destroy(layer);
                    break;
                }
            }

            // Count only layers contributing to the measured geometry.
            measuredLayers++;
            measuredDepth += courseHeight;

            // Measure the layer after clipping it against the ground.
            if (measureStraight || measureSpurred || measureLehner ||
                rampMethod == RampMethodType.Spiral)
            {
                Vector3 size = layer.transform.localScale;
                grossLayerVolume += (double)size.x * size.y * size.z;
            }

            // Measure the exterior volume before modifying the visual geometry.
            if (rampMethod == RampMethodType.Spiral)
                netLayerVolume += CalculateSpiralExteriorVolume(layer);

            // Estimate exterior volume before graphical clipping.
            if (measureSpurred || measureLehner)
                netLayerVolume += CalculateSpiralExteriorVolume(
                    layer, fromY, toY, swapAxes: rampX,
                    deckLength: rampSurface.transform.localScale.x);

            CutAgainstPyramid(layer);

            // Measure the remaining graphical volume separately.
            if (measureSpurred && layer.activeSelf)
            {
                Vector3 s = layer.transform.localScale;
                drawn += (double)s.x * s.y * s.z;
            }

            // Straight ramps retain their existing visual clipping calculation.
            if (measureStraight && layer.activeSelf)
            {
                Vector3 size = layer.transform.localScale;
                netLayerVolume += (double)size.x * size.y * size.z;
            }

            // Update variables for the next iteration
            currentWidth = newWidth;
            currentYPosition -= courseHeight;            
        }

        // Store the actual volume of the generated straight ramp embankment.
        if (measureStraight)
        {
            EmbankmentVolume = (float)netLayerVolume;

            double removedVolume = grossLayerVolume - netLayerVolume;
            double removedPercentage = grossLayerVolume > 0.0
                ? removedVolume / grossLayerVolume
                : 0.0;

            Debug.Log($"Gross Stepped Embankment Volume: {grossLayerVolume:N2} m³, Removed: {removedPercentage:P2}, Net Volume: {netLayerVolume:N2} m³");
            Debug.Log($"Removed Embankment Volume: {removedVolume:N2} m³");
            Debug.Log($"Calculated Embankment Volume: {EmbankmentVolume:N2} m³");

            if (PyramidVolume > 0f)
                Debug.Log($"Embankment volume relative to pyramid volume: {netLayerVolume * 100.0 / PyramidVolume:N2} %");

            // Export an independent mathematical distribution of exterior fill.
            if (rampMethod == RampMethodType.Straight &&
                exportStraightEmbankment && !SetBackStraightRamp)
            {
                try
                {
                    ExportStraightEmbankment(DrawRow + 1, netLayerVolume);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("EMB1: " + ex.Message);
                }
            }
        }

        // Store each Spurred embankment independently.
        if (measureSpurred)
            spurredVolumes.Add((
                rampSurface.name,
                grossLayerVolume,
                netLayerVolume,
                drawn));

        // Accumulate each generated spiral embankment once.
        if (rampMethod == RampMethodType.Spiral || measureLehner)
        {
            spiralGrossVolume += grossLayerVolume;
            spiralNetVolume += netLayerVolume;
            spiralEmbankmentCount++;

            // EMB16A: Report each Lehner embankment independently.
            if (measureLehner)
            {
                Debug.Log(
                    $"EMB16C {rampSurface.name}: " +
                    $"overlap={lehnerOverlap - overlapBefore:F2} m3, " +
                    $"layers={measuredLayers}, normalDepth={measuredDepth:F2} m, " +
                    $"gross={grossLayerVolume:F2} m3, " +
                    $"exterior={netLayerVolume:F2} m3, " +
                    $"accumulated={spiralNetVolume:F2} m3");
            }

            EmbankmentVolume = (float)spiralNetVolume;
        }
    }

    /// <summary>
    /// Calculates the total height and horizontal setback at a specific row number.
    /// </summary>
    private void CalculateMetricsAtRow(int row, out float totalHeight, out float totalSetback)
    {
        totalHeight = 0f;
        totalSetback = 0f;
        float pyramidInclinationRad = PyramidInclination * Mathf.Deg2Rad;
        if (Mathf.Tan(pyramidInclinationRad) == 0) return;

        for (int i = 0; i <= row; i++)
        {
            float courseHeight = GetBlockHeightForRow(i);
            totalHeight += courseHeight;
            totalSetback += courseHeight / Mathf.Tan(pyramidInclinationRad);
        }
    }

    /// <summary>
    /// Calculate the entry point on the pyramid terrace for the straight ramp at a given height.
    /// </summary>
    /// <param name="currentHeight">La altura actual de la hilada que se está construyendo.</param>
    /// <returns>La coordenada 3D del punto de entrada en la terraza.</returns>
    public Vector3 GetStraightRampTerraceEntryPoint(float currentHeight)
    {
        // Calculate the horizontal setback at the current height.
        float pyramidInclinationRad = PyramidInclination * Mathf.Deg2Rad;
        if (Mathf.Tan(pyramidInclinationRad) == 0) return new Vector3(0, currentHeight, 0);
        float setback = currentHeight / Mathf.Tan(pyramidInclinationRad);

        // Calculate the position of the edge of the terrace.
        float faceOffset = (BaseSize / 2) - setback;
        float lateralOffset = 0f;

        // Apply the graphical ramp offsets only to the Straight method.
        // Apply the actual lateral ramp position to Spurred as well.
        if (rampMethod == RampMethodType.Straight ||
            rampMethod == RampMethodType.Spurred ||
            rampMethod == RampMethodType.Lehner)
            GetStraightRampOffsets(setback, out faceOffset, out lateralOffset);

        Vector3 entryPoint = Vector3.zero;

        // Match the entrance coordinates used by the rendered ramp.
        switch (StraightRampFace)
        {
            case RampPositionFace.NorthFace:
                entryPoint = new Vector3(lateralOffset, currentHeight, faceOffset);
                break;
            case RampPositionFace.SouthFace:
                entryPoint = new Vector3(-lateralOffset, currentHeight, -faceOffset);
                break;
            case RampPositionFace.EastFace:
                entryPoint = new Vector3(faceOffset, currentHeight, lateralOffset);
                break;
            case RampPositionFace.WestFace:
                entryPoint = new Vector3(-faceOffset, currentHeight, -lateralOffset);
                break;
        }

        return entryPoint;
    }

    /// <summary>
    /// Calculate the total volume of the entire pyramid.
    /// </summary>
    private void CalculateTotalVolume()
    {
        if (BaseSize <= 0 || Height <= 0)
        {
            PyramidVolume = 0;
            return;
        }

        // Formula for the volume of a square-based pyramid: (1/3) * side² * height
        PyramidVolume = (BaseSize * BaseSize * Height) / 3f;
        Debug.Log($"Theoretical full pyramid volume: {PyramidVolume:N2} m³");
    }

    /// <summary>
    /// Calculate the volume of the pyramid up to a specific course (a truncated pyramid).
    /// </summary>
    private void CalculateVolumeUntilRow(int targetRow)
    {
        if (targetRow < 0)
        {
            PyramidVolume = 0;
            return;
        }

        // Calculate the height of the truncated pyramid (the frustum).
        CalculateMetricsAtRow(targetRow, out float frustumHeight, out _);

        // Asegurarse de que la altura no exceda la altura total.
        frustumHeight = Mathf.Min(frustumHeight, Height);

        if (Height <= 0)
        {
            PyramidVolume = 0;
            return;
        }

        // Calculate the size of the upper base of the frustum using similarity of triangles.
        float heightOfCutOffPyramid = Height - frustumHeight;
        float topBaseSize = (heightOfCutOffPyramid * BaseSize) / Height;

        // Calculate the volume of the complete pyramid..
        float volumeFullPyramid = (BaseSize * BaseSize * Height) / 3f;

        // Calculate the volume of the small pyramid that is "cut" from the top.
        float volumeCutOffPyramid = (topBaseSize * topBaseSize * heightOfCutOffPyramid) / 3f;

        // The volume of the frustum is the difference.
        PyramidVolume = volumeFullPyramid - volumeCutOffPyramid;

        Debug.Log($"Pyramid volume calculated up to the row {targetRow} (Height: {frustumHeight:F2}m): {PyramidVolume:N2} m³");
    }

    /// <summary>
    /// Calculate the volume of the straight ramp embankment using the integral formula.
    /// </summary>
    /// <summary>
    /// Calculates the gross and clipped volume of the straight ramp embankment using the integral formula.
    /// </summary>
    private void CalculateEmbankmentVolume()
    {
        float ClippedEmbankmentVolume = 0;
        float IntrudingVolumePercentage = 0;
        if (RampInclination <= 0 || SideSlopeAngle <= 0 || SideSlopeAngle >= 90)
        {
            EmbankmentVolume = 0;            
            return;
        }

        int DrawRow = this.DrawRow;
        if (!DrawUntilRow)
            DrawRow = MaxHeightStraightRamp > 0 ? Mathf.FloorToInt(MaxHeightStraightRamp / blockheight) : DrawRow;

        // Get necessary parameters
        CalculateMetricsAtRow(DrawRow, out float h, out _); // h = Ramp start height
        float w = holeWideStraightRamp * blockwide;         // w = Ramp useful width
        float theta = RampInclination * Mathf.Deg2Rad;      // θ = Ramp angle in radians
        float alpha = SideSlopeAngle * Mathf.Deg2Rad;       // α = Side slope angle in radians

        if (h <= 0 || Mathf.Sin(theta) == 0)
        {
            EmbankmentVolume = 0;
            ClippedEmbankmentVolume = 0;
            IntrudingVolumePercentage = 0;
            return;
        }

        // Calculate intermediate values from the integral formula
        float L = h / Mathf.Sin(theta);             // L = Ramp length
        float sin_theta = Mathf.Sin(theta);
        float cot_alpha = 1f / Mathf.Tan(alpha);

        // Apply the integral formula to get the gross volume (V_free)
        // V_free = (w*sin(θ)/2)*L² + (cot(α)*sin²(θ)/3)*L³
        float term1 = (w * sin_theta / 2f) * (L * L);
        float term2 = (cot_alpha * (sin_theta * sin_theta) / 3f) * (L * L * L);
        EmbankmentVolume = term1 + term2;

        // Calculate the percentage of the volume that intrudes into the pyramid (p_inside)
        float denominator = 2f + (3f * w) / (h * cot_alpha);
        if (denominator == 0)
        {
            IntrudingVolumePercentage = 0;
            ClippedEmbankmentVolume = EmbankmentVolume;
            return;
        }
        IntrudingVolumePercentage = 1f / denominator;

        // Calculate the final clipped volume (V_clip)
        ClippedEmbankmentVolume = (1f - IntrudingVolumePercentage) * EmbankmentVolume;        

        Debug.Log($"Gross Embankment Volume (V_free): {EmbankmentVolume:N2} m³, Intrusion: {IntrudingVolumePercentage:P2}, Net Clipped Volume (V_clip): {ClippedEmbankmentVolume:N2} m³");

        EmbankmentVolume = ClippedEmbankmentVolume;

        //Debug.Log($"Embankment Volume (V_free-V_clip): {EmbankmentVolume:N2} m³");
    }


    /// <summary>
    /// Helper function to get the top 4 corners of the ramp surface in world coordinates.
    /// </summary>
    private Vector3[] GetWorldCorners(GameObject obj)
    {
        Vector3[] corners = new Vector3[4];
        Transform t = obj.transform;
        float width = t.localScale.x / 2f;
        float depth = t.localScale.z / 2f;
        float height = t.localScale.y / 2f;

        corners[0] = t.TransformPoint(new Vector3(-width, height, depth)); // Top-Far-Left
        corners[1] = t.TransformPoint(new Vector3(width, height, depth));  // Top-Far-Right
        corners[2] = t.TransformPoint(new Vector3(width, height, -depth)); // Top-Near-Right
        corners[3] = t.TransformPoint(new Vector3(-width, height, -depth));// Top-Near-Left

        return corners;
    }


    /// <summary>
    /// Gets the block height for a specific row.
    /// Uses the Khufu list if enabled and the row is within bounds, otherwise returns the default height.
    /// </summary>
    /// <param name="rowNumber">The absolute row number, starting from 0 at the base.</param>
    /// <returns>The height of the block for that row.</returns>
    private float GetBlockHeightForRow(int rowNumber)
    {
        if (selectedPyramid == PyramidType.Khufu)
        {
            if (useKhufuCourseHeights && rowNumber >= 0 && rowNumber < khufuCourseHeights.Count)
            {
                return khufuCourseHeights[rowNumber];
            }
        }
        // Caso Pirámide de Kefrén (NUEVO)
        else 
        if (selectedPyramid == PyramidType.Khafre)
        {
            if (useKhafreCourseHeights && rowNumber >= 0 && rowNumber < khafreCourseHeights.Count)
            {
                return khafreCourseHeights[rowNumber];
            }
        }
        // Fallback to the default block height if the option is disabled or the row is out of bounds.
        return this.blockheight;
    }

    /// <summary>
    /// Sets the transparency for all GameObjects with the "Block" tag under the main parent.
    /// </summary>
    /// <param name="alpha">The transparency level, from 0 (invisible) to 1 (opaque).</param>
    public void SetPyramidTransparency(float alpha)
    {
        float pyramidTransparency = Mathf.Clamp01(alpha); // Ensure value is between 0 and 1

        if (objParent == null) return;
        if (m_Material == null)
        {
            Debug.LogError("Transparent Block Material is not assigned in the Inspector.");
            return;
        }

        // Get all renderers in the children of the parent object
        Renderer[] renderers = objParent.GetComponentsInChildren<Renderer>();

        foreach (Renderer renderer in renderers)
        {
            // Only affect objects tagged as "Block"
            if (renderer.gameObject.CompareTag("Block"))
            {
                renderer.material = m_Material;
                Color color = renderer.material.color;
                color.a = pyramidTransparency;
                renderer.material.color = color;                
            }
        }
    }

    /// <summary>
    /// Calculates the force required to pull a single block up the mezzanine ramp.
    /// </summary>
    private float CalculatePullForce(float mass, float rampAngleRad, float rampFrictionCoeff, out float totalPullForce)
    {
        float sinTheta = Mathf.Sin(rampAngleRad);
        float cosTheta = Mathf.Cos(rampAngleRad);

        float forceParallel = mass * g * sinTheta;
        float forceFriction = mass * g * cosTheta * rampFrictionCoeff;
        totalPullForce = forceParallel + forceFriction; // This is the raw force needed

        if (useCapstan)
        {
            float forceMultiplier = Mathf.Exp(frictionCoefCapstan * capstanWrapAngleRadians);
            return totalPullForce / forceMultiplier; // This is the final force to apply
        }
        else
        {
            return totalPullForce; // No capstan, final force is the raw force
        }
    }

    /// <summary>
    /// Calculates the number of pullers required for a given force.
    /// </summary>
    private int CalculatePullers(float totalForceToApply)
    {
        if (forcePerPullerNewtons <= 0) return 0;
        return Mathf.CeilToInt(totalForceToApply / forcePerPullerNewtons);
    }

    /// <summary>
    /// Calculates the total work (energy) in MegaJoules to move one block.
    /// </summary>
    private float CalculateWork(float mass, float distanceOnRamp, float rampAngleRad, float frictionCoeff)
    {
        // Work on ramp = (Force) * distance
        float sinTheta = Mathf.Sin(rampAngleRad);
        float cosTheta = Mathf.Cos(rampAngleRad);
        float totalPullForce = (mass * g * sinTheta) + (mass * g * cosTheta * frictionCoeff);
        float workOnRamp_J = totalPullForce * distanceOnRamp;

        // Work on horizontal transfer
        float workHorizontal_J = (mass * g * frictionCoeff) * horizontalTransferDistanceMeters;

        return (workOnRamp_J + workHorizontal_J) / 1000000f; // Convert to MegaJoules
    }

    /// <summary>
    /// Processes and logs the calculations for moving granite megaliths for a specific course.
    /// </summary>
    private void ProcessGraniteCalculations(int row, float currentCourseHeight)
    {
        //if (!showInfoGranite || csvgranitewriter == null) return;
        if (endCourseGableteKingsChamber==0) endCourseGableteKingsChamber = endCourseKingsChamber;
        if (row > endCourseGableteKingsChamber) return;

        // Calculate blocks for *this course*
        float totalCourses = (endCourseKingsChamber - startCourseKingsChamber) + 1;
        if (totalCourses <= 0 && row>startCourseKingsChamber) return;

        float remainingPercentage = 0f;
        if (row < startCourseKingsChamber)
        {
            remainingPercentage = 1.0f;
        }
        else if (row > endCourseKingsChamber)
        {
            remainingPercentage = 0.0f;
        }
        else
        {
            float totalCoursesInRange = (endCourseKingsChamber - startCourseKingsChamber) + 1;
            if (totalCoursesInRange <= 0) totalCoursesInRange = 1;
            float coursesCompleted = row - startCourseKingsChamber;
            remainingPercentage = Mathf.Clamp01(1.0f - (coursesCompleted / totalCoursesInRange));
        }

        float remainingPercentageLimestone = 0f;
        if (row < endCourseKingsChamber)
        {
            remainingPercentageLimestone = 1.0f;
        }
        else if (row > endCourseGableteKingsChamber)
        {
            remainingPercentageLimestone = 0.0f;
        }
        else 
        {
            float totalCoursesInRangeLimestone = (endCourseGableteKingsChamber - endCourseKingsChamber);
            if (totalCoursesInRangeLimestone <= 0) totalCoursesInRangeLimestone = 1;
            float coursesCompletedLimestone = endCourseGableteKingsChamber - row;
            remainingPercentageLimestone = 1.0f - Mathf.Clamp01(1.0f - (coursesCompletedLimestone / totalCoursesInRangeLimestone));
        }

        int blocks10t = (int)Mathf.Ceil(numberOfGranite10tons * remainingPercentage);
        int blocks40t = (int)Mathf.Ceil(numberOfLimestone40tons * remainingPercentageLimestone);
        int blocks50t = (int)Mathf.Ceil(numberOfGranite50tons * remainingPercentage);
        int blocks60t = (int)Mathf.Ceil(numberOfGranite60tons * remainingPercentage);
        int blocks70t = (int)Mathf.Ceil(numberOfGranite70tons * remainingPercentage);
        int blocks80t = (int)Mathf.Ceil(numberOfGranite80tons * remainingPercentage);
        int totalBlocksThisCourse = blocks10t + blocks40t + blocks50t + blocks60t + blocks70t + blocks80t;

        if (totalBlocksThisCourse == 0) return;

        // Calculate distances and ramp angle
        float rampAngleRad = mezzanineRampAngleDegrees * Mathf.Deg2Rad;
        float verticalDistance = currentCourseHeight;
        if (Mathf.Sin(rampAngleRad) == 0) return;
        float distanceOnRamp = verticalDistance / Mathf.Sin(rampAngleRad);

        // Calculate forces and pullers per block type
        float forceToApply10t = CalculatePullForce(10000, rampAngleRad, mezzanineFrictionCoef, out float rawForce10t);
        float forceToApply40t = CalculatePullForce(40000, rampAngleRad, mezzanineFrictionCoef, out float rawForce40t);
        float forceToApply50t = CalculatePullForce(50000, rampAngleRad, mezzanineFrictionCoef, out float rawForce50t);
        float forceToApply60t = CalculatePullForce(60000, rampAngleRad, mezzanineFrictionCoef, out float rawForce60t);
        float forceToApply70t = CalculatePullForce(70000, rampAngleRad, mezzanineFrictionCoef, out float rawForce70t);
        float forceToApply80t = CalculatePullForce(80000, rampAngleRad, mezzanineFrictionCoef, out float rawForce80t);

        // TotalPullers is the team size needed *without* a capstan
        totalPullers10t = CalculatePullers(rawForce10t);
        totalPullers40t = CalculatePullers(rawForce40t);
        totalPullers50t = CalculatePullers(rawForce50t);
        totalPullers60t = CalculatePullers(rawForce60t);
        totalPullers70t = CalculatePullers(rawForce70t);
        totalPullers80t = CalculatePullers(rawForce80t);

        // CapstanOperators is the smaller team applying the *reduced* force
        capstanOperators10t = CalculatePullers(forceToApply10t);
        capstanOperators40t = CalculatePullers(forceToApply40t);
        capstanOperators50t = CalculatePullers(forceToApply50t);
        capstanOperators60t = CalculatePullers(forceToApply60t);
        capstanOperators70t = CalculatePullers(forceToApply70t);
        capstanOperators80t = CalculatePullers(forceToApply80t);

        // Calculate Work (Energy) for this course
        float work10t_MJ = CalculateWork(10000, distanceOnRamp, rampAngleRad, mezzanineFrictionCoef) * blocks10t;
        float work40t_MJ = CalculateWork(40000, distanceOnRamp, rampAngleRad, mezzanineFrictionCoef) * blocks40t;
        float work50t_MJ = CalculateWork(50000, distanceOnRamp, rampAngleRad, mezzanineFrictionCoef) * blocks50t;
        float work60t_MJ = CalculateWork(60000, distanceOnRamp, rampAngleRad, mezzanineFrictionCoef) * blocks60t;
        float work70t_MJ = CalculateWork(70000, distanceOnRamp, rampAngleRad, mezzanineFrictionCoef) * blocks70t;
        float work80t_MJ = CalculateWork(80000, distanceOnRamp, rampAngleRad, mezzanineFrictionCoef) * blocks80t;
        float totalWorkThisCourse_MJ = work10t_MJ + work40t_MJ + work50t_MJ + work60t_MJ + work70t_MJ + work80t_MJ;

        // Calculate Time for this course
        float setupTime_hours = 0;
        if (setupTimePerCourseGroups > 0)
        {
            setupTime_hours = setupTimePerCourseHours * setupTimePerCourseGroups * remainingPercentage;
            if (row > endCourseKingsChamber && row < endCourseKingsChamber)
                setupTime_hours = setupTimePerCourseHours * setupTimePerCourseGroups * remainingPercentageLimestone;
            if (setupTime_hours< setupTimePerCourseHours) {
                setupTime_hours = setupTimePerCourseHours;
            }
        }

        float timeOnRamp_sec = 0;
        if (pullingSpeedRampMetersPerSecond > 0)
        {
            timeOnRamp_sec = distanceOnRamp / pullingSpeedRampMetersPerSecond;
        }

        float timeOnTerrace_sec = 0;
        if (pullingSpeedTerraceMetersPerSecond > 0)
        {
            timeOnTerrace_sec = horizontalTransferDistanceMeters / pullingSpeedTerraceMetersPerSecond;
        }

        float timePerTrip_sec = timeOnRamp_sec + timeOnTerrace_sec;

        float totalDisplacementTime_hours = (timePerTrip_sec * totalBlocksThisCourse) / 3600f;
        float totalTimeThisCourse_hours = setupTime_hours + totalDisplacementTime_hours;

        // Calculate Working Years
        float totalTimeThisCourse_minutes = totalTimeThisCourse_hours * 60f;
        float totalTimeThisCourse_years = 0f;
        if (WorkingYearMinutes > 0)
        {
            totalTimeThisCourse_years = totalTimeThisCourse_minutes / WorkingYearMinutes;
        }

        // Accumulate total time
        totalGraniteMoveTimeWorkingYears += totalTimeThisCourse_years;

        // Log to CSV

        // Create formatted string for pullers: TotalPullers(CapstanOperators)xNumBlocks
        var pullerLogParts = new List<string>();

        // Add log part only if there are blocks of that type
        if (blocks10t > 0)
        {
            pullerLogParts.Add($"{totalPullers10t}({capstanOperators10t})x{blocks10t} 10t");
        }
        if (blocks40t > 0)
        {
            pullerLogParts.Add($"{totalPullers40t}({capstanOperators40t})x{blocks40t} 40t");
        }
        if (blocks50t > 0)
        {
            pullerLogParts.Add($"{totalPullers50t}({capstanOperators50t})x{blocks50t} 50t");
        }
        if (blocks60t > 0)
        {
            pullerLogParts.Add($"{totalPullers60t}({capstanOperators60t})x{blocks60t} 60t");
        }
        if (blocks70t > 0)
        {
            pullerLogParts.Add($"{totalPullers70t}({capstanOperators70t})x{blocks70t} 70t");
        }
        if (blocks80t > 0)
        {
            pullerLogParts.Add($"{totalPullers80t}({capstanOperators80t})x{blocks80t} 80t");
        }

        // Join the parts with " | "
        string pullersLogString = string.Join(" | ", pullerLogParts);

        if (showInfoGranite)
            csvgranitewriter.WriteLine(
            $"{row};" +
            $"{remainingPercentage:F1};" +
            $"{currentCourseHeight:F2};" +
            $"{mezzanineRampAngleDegrees:F1};" +
            $"{distanceOnRamp:F1};" +
            $"{horizontalTransferDistanceMeters:F1};" +
            $"{totalBlocksThisCourse};" +
            $"{totalDisplacementTime_hours:F2};" +
            $"{setupTime_hours:F2};" +
            $"{totalTimeThisCourse_hours:F2};" +
            $"{totalTimeThisCourse_years:F5};" + // UPDATED COLUMN
            $"{pullersLogString};" +
            $"{totalWorkThisCourse_MJ:F3}"
        );
    }

    /// <summary>
    /// Dynamically calculates the turning points (iterations) of the
    /// helical ramp based on the coupled geometry from S4 (Fig S4.1).
    /// h = (B * tan(a)) / (1 + (tan(a) / tan(b)))
    /// </summary>
    public List<TurningPoint> CalculateIERTurningPoints()
    {
        var turningPoints = new List<TurningPoint>();
        float currentHeight = 0f;
        int iteration = 1;

        // Convert angles from degrees to radians for trigonometric functions
        float rampAngleRad = this.RampInclination * Mathf.Deg2Rad; // Alpha (a)
        float pyramidAngleRad = this.PyramidInclination * Mathf.Deg2Rad; // Beta (b)

        // Pre-calculate tangents
        float tanRamp = Mathf.Tan(rampAngleRad);
        // Use the effective face slope of the constructed pyramid.
        float tanPyramid = (rampMethod == RampMethodType.Integrated &&
                            optionRamp == 1 && BaseSize > 0f &&
                            !useKhufuCourseHeights && !useKhafreCourseHeights)
            ? 2f * Height / BaseSize
            : Mathf.Tan(pyramidAngleRad);

        // Error checking for invalid parameters
        if (tanRamp <= 0)
        {
            Debug.LogError("RampInclination must be positive to calculate turns.");
            return turningPoints; // Returns an empty list
        }
        if (tanPyramid <= 0)
        {
            Debug.LogError("PyramidInclination must be positive to calculate turns.");
            return turningPoints; // Returns an empty list
        }

        // Calculate the ratio term from the derived formula
        float tanRatio = tanRamp / tanPyramid;
        
        while (currentHeight < this.Height && iteration < MAX_TURNING_ITERATIONS)
        {
            // Calculate B (currentBaseSize) at the currentHeight
            // B(h) = BaseSize * (1 - h / Height)
            float currentBaseSize = this.BaseSize * (1f - (currentHeight / this.Height));

            if (currentBaseSize < this.blockwide)
            {
                break; // Pyramid is too narrow to continue
            }

            // Calculate verticalGain (h) using the correct formula from S4 
            // h = (B * tan(a)) / (1 + (tan(a) / tan(b)))
            float verticalGain = (currentBaseSize * tanRamp) / (1f + tanRatio);

            // Match the complete courses used by the main construction algorithm.
            if (rampMethod == RampMethodType.Integrated && optionRamp == 1 &&
                !useKhufuCourseHeights && !useKhafreCourseHeights)
            {
                verticalGain = Mathf.RoundToInt(verticalGain / blockheight)
                               * blockheight;
            }


            if (verticalGain < 0.001f)
            {
                break; // Insignificant gain, avoid infinite loop near apex
            }

            // Calculate the new turning point height
            float newHeight = currentHeight + verticalGain;

            if (newHeight >= this.Height)
            {
                break; // The next turn would be above the apex
            }

            // Save this turning point
            // Avoid cumulative floating-point errors at course boundaries.
            int course = (rampMethod == RampMethodType.Integrated &&
                          optionRamp == 1 &&
                          !useKhufuCourseHeights && !useKhafreCourseHeights)
                ? Mathf.RoundToInt(newHeight / blockheight)
                : GetCourseAtHeight(newHeight);

            int blocksOnCourse = GetBlockCountForCourse(course);
            if (Math.Sqrt(blocksOnCourse) * blockwide < minBaseSize2Ramps / 2)
            {
                break; // maximum base size reached half for 2 ramps  
            }

            turningPoints.Add(new TurningPoint(iteration, newHeight, course, blocksOnCourse));

            // Prepare the next iteration
            currentHeight = newHeight;
            iteration++;
        }

        return turningPoints;
    }

    /// <summary>
    /// Calculates the height (h) of a terrace based on the number of blocks
    /// it contains, using your formula N = (Blocks per Side)^2.
    /// </summary>
    public float FindHeightForTerraceBlockCount(int targetBlockCount)
    {
        // Based on your clarification: "the total blocks would be its square"
        // We invert this logic to find the blocks per side:
        float blocksPerSide = Mathf.Sqrt(targetBlockCount);

        // Calculate the length of that terrace side
        float targetSideLength = blocksPerSide * this.blockwide;

        // Invert the pyramid slope formula to find the height (h)
        // Side(h) = BaseSize * (1 - h / Height)
        //... solving for h:
        // h = Height * (1 - (Side(h) / BaseSize))
        float calculatedHeight = Height * (1f - (targetSideLength / BaseSize));

        return calculatedHeight;
    }

    /// <summary>
    /// Gets the cumulative height from the base to the TOP of a given course number.
    /// Uses the discrete khufuCourseHeights array if enabled.
    /// </summary>
    public float GetHeightAtCourse(int course)
    {
        double sum = 0;
        for (int rowIndex = 0; rowIndex < course; rowIndex++)
        {
            float thickness = GetBlockHeightForRow(rowIndex);
            if (thickness <= 0 || float.IsNaN(thickness) || float.IsInfinity(thickness))
                throw new InvalidOperationException("Invalid course thickness.");
            sum += thickness;
        }
        return (float)sum;
    }

    /// <summary>
    /// Converts a height in meters to a course (row) number.
    /// Now supports discrete course heights via the khufuCourseHeights array.
    /// </summary>
    public int GetCourseAtHeight(float targetHeight)
    {
        if (targetHeight <= 0) return 0;
        if (float.IsNaN(targetHeight) || float.IsInfinity(targetHeight))
            throw new ArgumentOutOfRangeException(nameof(targetHeight));

        double sum = 0;
        for (int rowIndex = 0; rowIndex < 10000; rowIndex++)
        {
            float thickness = GetBlockHeightForRow(rowIndex);
            if (thickness <= 0 || float.IsNaN(thickness) || float.IsInfinity(thickness))
                throw new InvalidOperationException("Invalid course thickness.");
            sum += thickness;
            if (sum >= targetHeight - 0.00001f) return rowIndex + 1;
        }
        throw new InvalidOperationException("Course search limit exceeded.");
    }

    /// <summary>
    /// Finds the nearest IER turning point (Iteration and Height)
    /// to a given targetHeight.
    /// </summary>
    public TurningPoint FindNearestIERTurn(float targetHeight)
    {
        // Use the _ierTurningNodes list that was dynamically calculated in Start()
        if (_ierTurningNodes == null || _ierTurningNodes.Count == 0)
        {
            // This should only happen if RampInclination is <= 0
            return default(TurningPoint); // Returns an empty (default) turn
        }

        // Find the nearest turn using Linq, comparing the
        // absolute height difference.
        TurningPoint nearestTurn = _ierTurningNodes
         .OrderBy(turn => Mathf.Abs(turn.Height - targetHeight))
         .First();

        return nearestTurn;
    }

    /// <summary>
    /// Calculates the total number of blocks on a specific course (terrace).
    /// This is the inverse function of FindHeightForTerraceBlockCount.
    /// </summary>
    public int GetBlockCountForCourse(int course)
    {
        // Find the actual cumulative height at the top of this course
        // This respects the useKhufuCourseHeights setting
        float h = GetHeightAtCourse(course);

        // Calculate the side length of the pyramid terrace at that height
        // Side(h) = BaseSize * (1 - h / Height)
        float terraceSideLength = this.BaseSize * (1f - (h / this.Height));

        // Calculate how many blocks fit on one side
        float blocksPerSide = terraceSideLength / this.blockwide;

        // Calculate total blocks (N = side * side), as per your formula
        float totalBlockCount = blocksPerSide * blocksPerSide;

        // Return the integer number of blocks
        return Mathf.RoundToInt(totalBlockCount);
    }

    public RampTargetMetrics CalculateRampTargetMetrics(int targetRow)
    {
        RampTargetMetrics result = new RampTargetMetrics();
        result.IsValid = false;

        if (targetRow < 0) return result;

        float currentBaseSize = BaseSize;
        float currentHeight = 0f;
        int currentRowIndex = 0; 
        int level = 0;           

        float rampTg = Mathf.Tan(RampInclination * Mathf.Deg2Rad);
        float pyrTg = Mathf.Tan(PyramidInclination * Mathf.Deg2Rad);

        int startFaceOffset = 0;
        switch (SingleRampFaceStart)
        {
            case RampPositionFace.NorthFace: startFaceOffset = 3; break;
            case RampPositionFace.WestFace: startFaceOffset = 0; break;
            case RampPositionFace.SouthFace: startFaceOffset = 1; break;
            case RampPositionFace.EastFace: startFaceOffset = 2; break;
        }

        while (currentHeight < Height)
        {
            float h_level_theoretical = currentBaseSize * rampTg * pyrTg / (rampTg + pyrTg);

            float h_level_accumulated = 0f;
            int coursesInThisLevel = 0;
            int tempRowCounter = currentRowIndex;

            while (true)
            {
                float nextCourseHeight = GetBlockHeightForRow(tempRowCounter);

                if ((h_level_accumulated + nextCourseHeight) > h_level_theoretical && h_level_accumulated > 0) break;
                if ((currentHeight + h_level_accumulated + nextCourseHeight) > Height) break;

                if (tempRowCounter == targetRow)
                {
                    result.Level = level;
                    result.Height = currentHeight + h_level_accumulated;

                    float sep_total_level = currentBaseSize * rampTg / (rampTg + pyrTg);
                    float sepi = sep_total_level * (h_level_accumulated / h_level_theoretical);

                    float bs2 = currentBaseSize / 2;

                    float h_local = h_level_accumulated;
                    Vector3 localPos = new Vector3(bs2 - sepi, h_local, -(bs2 - sepi));

                    int effectiveFaceIndex = (level + startFaceOffset) % 4;

                    result.FaceIndex = effectiveFaceIndex;
                    Quaternion rotation = Quaternion.identity;

                    switch (effectiveFaceIndex)
                    {
                        case 0:
                            result.FaceName = "North";
                            rotation = Quaternion.Euler(0, 0, 0);
                            break;
                        case 1:
                            result.FaceName = "East";
                            rotation = Quaternion.Euler(0, 90, 0);
                            break;
                        case 2:
                            result.FaceName = "South";
                            rotation = Quaternion.Euler(0, 180, 0);
                            break;
                        case 3:
                            result.FaceName = "West";
                            rotation = Quaternion.Euler(0, 270, 0);
                            break;
                    }

                    Vector3 flatLocalPos = new Vector3(localPos.x, 0, localPos.z);
                    Vector3 rotatedPos = rotation * flatLocalPos;
                    rotatedPos.y = result.Height; // height

                    result.Position = rotatedPos;

                    if (objParent != null)
                    {
                        result.Position += objParent.transform.position;
                    }

                    result.IsValid = true;
                    return result;
                }

                h_level_accumulated += nextCourseHeight;
                coursesInThisLevel++;
                tempRowCounter++;
            }

            // Next level
            float sep_level_final = currentBaseSize * rampTg / (rampTg + pyrTg);
            currentBaseSize -= (2 * PathWide + 2 * PathSeparation + 2 * sep_level_final);
            currentHeight += h_level_accumulated;
            currentRowIndex += coursesInThisLevel;
            level++;

            if (currentBaseSize <= 0 || coursesInThisLevel == 0) break;
        }

        return result;
    }

    /// <summary>
    /// Calculates a position at a specific distance from the center (origin) that lies on the line
    /// connecting the center and a target point.
    /// Calcula una posición a una distancia específica del centro que pasa por la línea
    /// que une el centro y el punto objetivo.
    /// </summary>
    /// <param name="targetPoint">The point that defines the direction vector from the center.</param>
    /// <param name="distanceFromCenter">The desired distance from the center (0,0,0).</param>
    /// <returns>The calculated position Vector3.</returns>
    public Vector3 GetTargetPositionFromCenter(Vector3 targetPoint, float distanceFromCenter)
    {
        // We assume the "center" of the pyramid is the position of the parent object (objParent)
        // or the origin (0,0,0) if we want to be purely local.
        // Since CalculateRampTargetMetrics returns WORLD coordinates (if objParent != null),
        // we will use the position of objParent as the "center" of the pyramid's universe.

        Vector3 center = (objParent != null) ? objParent.transform.position : Vector3.zero;

        // Calculate the direction from the center to the target point.
        Vector3 direction = (targetPoint - center).normalized;

        // Calculate the new point at the desired distance
        Vector3 resultPosition = center + (direction * distanceFromCenter);

        return resultPosition;
    }

    /// <summary>
    /// Moves the camera in an orbit around the pyramid.
    /// </summary>
    private IEnumerator OrbitCameraAroundPyramid()
    {
        Debug.Log("Starting camera orbit...");

        Vector3 centerPoint = objParent.transform.position + new Vector3(0, Height / 3f, 0); 

        float maxDimension = Mathf.Max(BaseSize, Height);
        float distance = maxDimension * camOrbitDistanceFactor;
        float heightOffset = Height * camOrbitHeightOffsetFactor; 

        Vector3 startOffset = new Vector3(0, heightOffset, -distance);
        cam.transform.position = centerPoint + startOffset;
        cam.transform.LookAt(centerPoint);

        while (OrbitCameraOnFinish)
        {
            cam.transform.RotateAround(centerPoint, Vector3.up, OrbitSpeed * Time.deltaTime);

            cam.transform.LookAt(centerPoint);

            yield return null; 
        }
    }

    // Get a random position on the terrace for block placement
    private Vector3 GetRandomPositionOnTerrace(int row, float currentBaseSize, float currentHeight, float blockHeightY)
    {
        float offsetX = 0;
        float offsetZ = 0;
        float halfBase = currentBaseSize / 3; // Range within third of the base size

        if (row % 2 == 0)
        {
            offsetX = UnityEngine.Random.Range(horizontalTransferDistanceMeters, halfBase);
            offsetZ = UnityEngine.Random.Range(horizontalTransferDistanceMeters, halfBase);
        }
        else 
        {
            offsetX = UnityEngine.Random.Range(horizontalTransferDistanceMeters, halfBase);
            offsetZ = -UnityEngine.Random.Range(horizontalTransferDistanceMeters, halfBase);
        }

        Vector3 localPos = new Vector3(offsetX, currentHeight + graniteRockPrefab1.transform.localScale.y / 2, offsetZ); 

        localPos.y = currentHeight + 0.75f + blockHeightY / 2;

        return objParent.transform.position + localPos;
    }

    // Store the actual Spurred spiral vertices in pyramid-relative coordinates.
    private readonly List<Vector3> spurredPath = new List<Vector3>();

    // Horizontal transfer between the straight and spiral ramp axes.
    private float spurredTransferDistance = 0f;

    // Use independent spiral geometry for the supported Spurred configuration.
    private bool UseIndependentSpurredSpiral()
    {
        return rampMethod == RampMethodType.Spurred &&
               optionRamp == 1 &&
               StraightRampFace == RampPositionFace.EastFace &&
               SingleRampFaceStart == RampPositionFace.EastFace &&
               directionRampsClockwise &&
               !DrawUntilRow && !DrawOnlyRow && !DrawUntilTurn &&
               !halfPyramid && !Sequenced &&
               !SetBackStraightRamp &&
               MinHeightSpiralRamp > 0f &&
               MinHeightSpiralRamp < MaxHeightStraightRamp &&
               RampInclination > 0f && RampInclination < 90f;
    }

    // Build the external spiral from the straight ramp entrance.
    private void BuildSpurredPath(Vector3 centre, Quaternion rampRotation)
    {
        float slope = Mathf.Tan(RampInclination * Mathf.Deg2Rad);
        float width = holeWide * blockwide;

        // Preserve the existing external ramp offset.
        float offset = (blockwide + 1f) * spiralRampSeparation * 0.5f
            - (holeWide - 2f) * blockwide * 0.5f - 0.7f;

        // Reproduce the straight ramp transform without instantiation.
        var t = (
            position: centre,
            up: rampRotation * Vector3.up,
            forward: rampRotation * Vector3.forward,
            right: rampRotation * Vector3.right,
            localScale: new Vector3(holeWideStraightRamp * blockwide, 0.25f, 1f)
        );

        // Locate the upper walking surface at the transfer height.
        Vector3 topCentre = t.position + t.up * (t.localScale.y * 0.5f);

        float targetY = objParent.transform.position.y
            + MinHeightSpiralRamp;

        if (Mathf.Abs(t.forward.y) < 0.0001f)
            return;

        Vector3 start = topCentre + t.forward *
            ((targetY - topCentre.y) / t.forward.y);

        // Move the entrance towards the outside corner.
        float firstRadius = BaseSize * 0.5f
            - CalculateSetbackForHeight(MinHeightSpiralRamp) + offset;

        if (Mathf.Abs(t.right.z) > 0.0001f)
        {
            float lateralShift =
                (objParent.transform.position.z - firstRadius - start.z)
                / t.right.z;

            lateralShift = Mathf.Clamp(lateralShift,
                -t.localScale.x * 0.5f, t.localScale.x * 0.5f);

            start += t.right * lateralShift;

            // Store the actual lateral transfer after width clamping.
            spurredTransferDistance = Mathf.Abs(lateralShift);
        }

        Vector3 origin = objParent.transform.position;

        // Store the first vertex at the connection height.
        spurredPath.Add(start - origin);

        Debug.Log($"SPR3C - Spiral entrance: {start:F3}");

        // Start on the adjacent face and continue clockwise.
        for (int segment = 0; segment < 100; segment++)
        {
            float y = start.y - origin.y;

            float currentBase = BaseSize
                - 2f * CalculateSetbackForHeight(y);

            if (currentBase <= 2f * width || y >= Height)
                break;

            Quaternion turn = Quaternion.Euler(0f, segment * 90f, 0f);

            // Solve the rise using the actual horizontal travel distance.
            float rise = 0f;
            Vector3 end = start;

            for (int j = 0; j < 10; j++)
            {
                float radius = BaseSize * 0.5f
                    - CalculateSetbackForHeight(y + rise) + offset;

                end = origin + turn *
                    new Vector3(-radius, y + rise, -radius);

                float horizontal = new Vector2(
                    end.x - start.x, end.z - start.z).magnitude;

                rise = horizontal * slope;
            }

            if (rise < 0.001f)
                break;

            float endRadius = BaseSize * 0.5f
                - CalculateSetbackForHeight(y + rise) + offset;

            end = origin + turn *
                new Vector3(-endRadius, y + rise, -endRadius);

            // Clip the last segment if it exceeds the pyramid height.
            if (y + rise > Height)
                end = Vector3.Lerp(start, end, (Height - y) / rise);

            // Store the endpoint for both transport and rendering.
            spurredPath.Add(end - origin);
            start = end;
        }
    }

    // Interpolate the actual spiral entrance at the requested height.
    private Vector3 GetSpurredEntryPoint(float currentHeight)
    {
        for (int i = 1; i < spurredPath.Count; i++)
        {
            Vector3 a = spurredPath[i - 1];
            Vector3 b = spurredPath[i];

            if (currentHeight <= b.y)
            {
                float progress = Mathf.InverseLerp(a.y, b.y, currentHeight);
                return Vector3.Lerp(a, b, progress);
            }
        }

        // Keep the last available entrance above the spiral endpoint.
        return spurredPath[spurredPath.Count - 1];
    }

    private void DrawSpurredSpiral()
    {
        float width = holeWide * blockwide;
        float thickness = blockheight * 0.5f + 0.4f;
        Vector3 origin = objParent.transform.position;

        // Draw the same segments used for transport calculations.
        for (int segment = 0; segment + 1 < spurredPath.Count; segment++)
        {
            Vector3 start = origin + spurredPath[segment];
            Vector3 end = origin + spurredPath[segment + 1];
            float y = start.y - origin.y;

            Vector3 direction = end - start;
            float length = direction.magnitude;

            if (length < 0.001f)
                break;

            float yaw = Mathf.Atan2(-direction.z, direction.x)
                * Mathf.Rad2Deg;

            float angle = Mathf.Atan2(direction.y,
                new Vector2(direction.x, direction.z).magnitude)
                * Mathf.Rad2Deg;

            Quaternion rotation = Quaternion.Euler(0f, yaw, angle);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Spurred_floor_" + segment;
            floor.tag = "Ramp";
            floor.transform.SetParent(objParent.transform, true);

            floor.transform.localScale =
                new Vector3(length, thickness, width);

            floor.transform.rotation = rotation;

            // Align the upper surface with the calculated endpoints.
            floor.transform.position = (start + end) * 0.5f
                - rotation * Vector3.up * (thickness * 0.5f);

            floor.GetComponent<MeshRenderer>().material =
                m_Material_floor ? m_Material_floor : m_Material;

            floor.isStatic = true;

            DrawSteppedEmbankment(floor, false);

            Debug.Log($"SPR3C - Segment {segment}: " +
                $"{y:F2} -> {end.y - origin.y:F2} m, " +
                $"Length: {length:F2} m, Angle: {angle:F2} degrees");

            start = end;
        }
    }

    /// <summary>
    /// Calcula la retranca horizontal (setback) para una altura dada basándose en la inclinación de la pirámide.
    /// </summary>
    /// <param name="height">La altura vertical desde la base.</param>
    /// <returns>La distancia horizontal desde el borde de la base hasta la cara de la pirámide a esa altura.</returns>
    public float CalculateSetbackForHeight(float height)
    {
        // Asegurarse de que el ángulo no sea 0 o 90 para evitar división por cero o infinito
        if (PyramidInclination <= 0 || PyramidInclination >= 90) return 0f;

        // Convertir grados a radianes para Mathf.Tan
        float angleRad = PyramidInclination * Mathf.Deg2Rad;

        // Fórmula: setbak = altura / tan(ángulo)
        return height / Mathf.Tan(angleRad);
    }

    /// <summary>
    /// Helper inteligente: Crea un GameObject o registra una instancia GPU según la configuración.
    /// </summary>
    private GameObject CreateBlock(GameObject prefab, Vector3 position,
    Quaternion rotation, Vector3 scale, Transform parent,
    bool deferGPU = false)
    {
        // Defer eligible blocks until ramp geometry is complete.
        if (deferGPU && useDirectGPUInstancing &&
            useGPUInstancing && isStatic && !isRigidBody &&
            rotation == Quaternion.identity)
        {
            pendingGPUBlocks.Add((prefab, position, scale, parent));
            return null;
        }

        // Preserve the standard GameObject creation path.
        GameObject obj = Instantiate(prefab, position, rotation);
        obj.transform.localScale = scale;

        if (parent != null)
            obj.transform.parent = parent;

        return obj;
    }

    void BakeAndClassify(GameObject container,
                        Dictionary<GameObject, List<Matrix4x4>> directGPUBlocks)
    {
        gpuBatches.Clear();
        materialToMesh.Clear();

        Dictionary<Material, List<Matrix4x4>> tempMatrixMap = new Dictionary<Material, List<Matrix4x4>>();

        // Register direct GPU blocks before processing physical objects.
        foreach (var entry in directGPUBlocks)
        {
            GameObject prefab = entry.Key;

            MeshRenderer renderer = prefab.GetComponent<MeshRenderer>();
            MeshFilter filter = prefab.GetComponent<MeshFilter>();

            if (!renderer || !filter || !filter.sharedMesh ||
                !renderer.sharedMaterial)
            {
                Debug.LogError($"Invalid GPU prefab: {prefab.name}");
                continue;
            }

            Material mat = renderer.sharedMaterial;

            if (!mat.enableInstancing)
                mat.enableInstancing = true;

            if (!mat.enableInstancing)
            {
                Debug.LogError($"GPU instancing unavailable: {prefab.name}");
                continue;
            }

            if (!tempMatrixMap.TryGetValue(mat, out var matrices))
            {
                tempMatrixMap.Add(mat, entry.Value);
                materialToMesh[mat] = filter.sharedMesh;
            }
            else
            {
                if (materialToMesh[mat] != filter.sharedMesh)
                {
                    Debug.LogError($"Different meshes share material: {mat.name}");
                    continue;
                }

                matrices.AddRange(entry.Value);
            }
        }

        // GetComponentsInChildren(true) obtiene TODOS: hijos, nietos, etc.
        // El 'true' incluye objetos desactivados, pero luego filtramos por activeInHierarchy
        Transform[] allTransforms = container.GetComponentsInChildren<Transform>(true);

        // Reuse the same list for compound objects.
        var childFilters = new List<MeshFilter>(4);

        foreach (Transform t in allTransforms)
        {
            // FILTRO: Tag "Block", que esté activo, y que NO sea el contenedor principal
            if (t.CompareTag("Block") && t.gameObject.activeInHierarchy && t != container.transform)
            {
                // Skip hierarchy searches for simple blocks.
                int filterCount = 1;

                if (t.childCount > 0)
                {
                    t.GetComponentsInChildren<MeshFilter>(false, childFilters);
                    filterCount = childFilters.Count;
                }

                string blockName = t.name;

                if (filterCount > 1 || blockName == "Cube (1)" || blockName == "Cube (2)")
                {
                    /*Material mat = childFilters[0].GetComponent<MeshRenderer>().sharedMaterial;

                    if (!materialToMesh.ContainsKey(mat))
                    {
                        materialToMesh[mat] = MeshCombine(t.gameObject);
                        tempMatrixMap[mat] = new List<Matrix4x4>();
                    }

                    tempMatrixMap[mat].Add(t.localToWorldMatrix);

                    // deactivate
                    t.gameObject.SetActive(false);*/
                }
                else if (filterCount == 1)
                {

                    MeshRenderer renderer = t.GetComponent<MeshRenderer>();
                    MeshFilter filter = t.GetComponent<MeshFilter>();

                    if (renderer != null && filter != null)
                    {
                        Material mat = renderer.sharedMaterial;

                        if (mat != null)
                        {
                            if (!mat.enableInstancing) mat.enableInstancing = true;

                            if (!mat.enableInstancing) continue;
                        }
                        else { continue; }

                        if (!tempMatrixMap.ContainsKey(mat))
                        {
                            tempMatrixMap[mat] = new List<Matrix4x4>();
                            materialToMesh[mat] = filter.sharedMesh;
                        }

                        // Use the existing world transformation matrix to avoid rebuilding it for each block.
                        tempMatrixMap[mat].Add(t.localToWorldMatrix);

                        // deactivate
                        t.gameObject.SetActive(false);
                    }
                }
            }
        }

        // BATCHING (Lotes de 1023)
        foreach (var entry in tempMatrixMap)
        {
            List<Matrix4x4[]> batches = new List<Matrix4x4[]>();
            for (int i = 0; i < entry.Value.Count; i += 1023)
            {
                int count = Mathf.Min(1023, entry.Value.Count - i);
                Matrix4x4[] batch = new Matrix4x4[count];
                entry.Value.CopyTo(i, batch, 0, count);
                batches.Add(batch);
            }
            gpuBatches[entry.Key] = batches;
        }

        // Report final GPU instance and batch counts.
        int totalGPUInstances = 0;
        int totalGPUBatches = 0;

        foreach (var batches in gpuBatches.Values)
        {
            totalGPUBatches += batches.Count;

            foreach (var batch in batches)
                totalGPUInstances += batch.Length;
        }

        Debug.Log($"OPT2D.4 - Final GPU instances: {totalGPUInstances:N0}, " +
            $"GPU batches: {totalGPUBatches:N0}");
}

    public static Mesh MeshCombine(GameObject parent)
    {
        // Obtenemos todos los MeshFilters de los hijos
        MeshFilter[] meshFilters = parent.GetComponentsInChildren<MeshFilter>();
        CombineInstance[] combine = new CombineInstance[meshFilters.Length];

        for (int i = 0; i < meshFilters.Length; i++)
        {
            combine[i].mesh = meshFilters[i].sharedMesh;
            // Esta línea es la clave: guarda la posición/rotación relativa al padre
            combine[i].transform = parent.transform.worldToLocalMatrix * meshFilters[i].transform.localToWorldMatrix;
        }

        Mesh combinedMesh = new Mesh();
        combinedMesh.name = "CombinedCorner";
        combinedMesh.CombineMeshes(combine);
        return combinedMesh;
    }

    /// <summary>
    /// Cuts and repositions a cube so it does not exceed a minimum height downwards.
    /// If it is entirely below, it disables it. If it crosses the limit, it cuts the most appropriate axis.
    /// </summary>
    public static void AdjustToMinHeight(GameObject cube, float minHeight)
    {
        Transform t = cube.transform;

        // Calculate the 8 vertices in world space
        Vector3[] vertices = new Vector3[8];
        int idx = 0;
        float maxY = float.MinValue;
        float minY = float.MaxValue;

        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 localPos = new Vector3(x * 0.5f, y * 0.5f, z * 0.5f);
                    Vector3 worldPos = t.TransformPoint(localPos);
                    vertices[idx++] = worldPos;

                    if (worldPos.y > maxY) maxY = worldPos.y;
                    if (worldPos.y < minY) minY = worldPos.y;
                }
            }
        }

        // Condition 1: Max point is below the limit -> Disable
        if (maxY <= minHeight)
        {
            cube.SetActive(false);
            return;
        }

        // Condition 2: Min point is above the limit -> All OK
        if (minY >= minHeight)
        {
            return;
        }

        // Condition 3: We need to cut. Calculate how much is below the limit.
        float deficitY = minHeight - minY;

        // Instead of assuming the ramp extends in Z, we evaluate the 3 local axes (X, Y, Z)
        // We look for the axis that contributes the most vertical drop to cut it.
        Vector3[] axes = { t.right, t.up, t.forward };
        float[] scales = { t.localScale.x, t.localScale.y, t.localScale.z };

        int bestAxis = -1;
        float maxVerticalSpan = 0f;

        for (int i = 0; i < 3; i++)
        {
            float axisSlopeY = Mathf.Abs(axes[i].y);
            // Only consider axes with a noticeable vertical inclination
            if (axisSlopeY > 0.001f)
            {
                // Total vertical height contributed by this axis
                float verticalSpan = scales[i] * axisSlopeY;
                if (verticalSpan > maxVerticalSpan)
                {
                    maxVerticalSpan = verticalSpan;
                    bestAxis = i;
                }
            }
        }

        // If for some strange reason it is completely flat
        if (bestAxis == -1)
        {
            cube.SetActive(false);
            return;
        }

        // Cut the winning axis
        float slopeY = Mathf.Abs(axes[bestAxis].y);
        float lengthToCut = deficitY / slopeY;

        // If we have to cut more than the object's length in that axis, we disable it
        if (lengthToCut >= scales[bestAxis])
        {
            cube.SetActive(false);
            return;
        }

        // Apply new scale
        Vector3 newScale = t.localScale;
        if (bestAxis == 0) newScale.x -= lengthToCut;
        else if (bestAxis == 1) newScale.y -= lengthToCut;
        else newScale.z -= lengthToCut;

        t.localScale = newScale;

        // Reposition so the top part stays anchored in place
        float sign = Mathf.Sign(axes[bestAxis].y);
        Vector3 shiftDirection = axes[bestAxis] * sign; // Vector that always points "up" in the world for that axis

        t.position += shiftDirection * (lengthToCut / 2f);
    }

    /// <summary>
    /// Approximates a cut of the cube against the main square pyramid's volume.
    /// It calculates the maximum penetration of the cube into the pyramid
    /// and cuts the cube's vertical axis so it rests just outside the slope.
    /// </summary>
    private void CutAgainstPyramid(GameObject cube)
    {
        Transform t = cube.transform;

        // Local helper to calculate the maximum penetration of the cube into the pyramid
        // given a hypothetical cut on a specific local axis and face direction.
        float GetMaxPenetrationWithCut(int axis, float sign, float cutLength)
        {
            Vector3 testScale = t.localScale;
            testScale[axis] -= cutLength;

            // The center shifts by half the cut length away from the cut face
            float centerShift = (cutLength / 2f) * (-sign);
            Vector3 localOffset = Vector3.zero;
            localOffset[axis] = centerShift;

            float maxP = 0f;
            float tanInc = Mathf.Tan(PyramidInclination * Mathf.Deg2Rad);

            // Evaluate the 8 corners of the hypothetically cut cube
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 localPos = new Vector3(x * 0.5f * testScale.x,
                                                       y * 0.5f * testScale.y,
                                                       z * 0.5f * testScale.z);
                        localPos += localOffset;

                        // Convert to world space
                        Vector3 worldPos = t.position + t.rotation * localPos;

                        // Calculate pyramid surface height at this X,Z position
                        float dx = Mathf.Abs(worldPos.x);
                        float dz = Mathf.Abs(worldPos.z);
                        float distFromCenter = Mathf.Max(dx, dz);

                        float distFromEdge = Mathf.Max(0f, (BaseSize / 2f) - distFromCenter);
                        float pyramidY = distFromEdge * tanInc;
                        pyramidY = Mathf.Min(pyramidY, Height); // Cap at flat top

                        float pen = Mathf.Max(0f, pyramidY - worldPos.y);
                        if (pen > maxP) maxP = pen;
                    }
                }
            }
            return maxP;
        }

        // Check if the original cube is penetrating at all
        float initialPen = GetMaxPenetrationWithCut(0, 1, 0f);
        if (initialPen <= 0.001f) return;

        // We will test cutting each of the 6 faces (3 axes * 2 directions)
        // to see which one clears the pyramid with the smallest percentage cut.
        float bestFraction = float.MaxValue;
        int bestAxis = -1;
        float bestSign = 0f;
        float bestCutLength = 0f;

        for (int axis = 0; axis < 3; axis++)
        {
            float currentScale = t.localScale[axis];
            if (currentScale < 0.001f) continue;

            for (int signInt = -1; signInt <= 1; signInt += 2)
            {
                float sign = signInt;

                // Quick check: if we eliminate this entire axis (99.9% cut), does it even escape?
                if (GetMaxPenetrationWithCut(axis, sign, currentScale * 0.999f) > 0.001f)
                {
                    continue; // This face can't solve the collision
                }

                // Binary search to find the exact minimum cut length for this face
                float low = 0f;
                float high = currentScale;
                float currentBestCut = currentScale;

                for (int iter = 0; iter < 24 && high - low > 0.001f; iter++) // Improve clipping precision for long ramp layers.
                {
                    float mid = (low + high) / 2f;
                    float pen = GetMaxPenetrationWithCut(axis, sign, mid);

                    if (pen <= 0.001f)
                    {
                        currentBestCut = mid; // This cut works, try to find a smaller one
                        high = mid;
                    }
                    else
                    {
                        low = mid; // Cut wasn't deep enough, we need more
                    }
                }

                float fraction = currentBestCut / currentScale;
                if (fraction < bestFraction)
                {
                    bestFraction = fraction;
                    bestAxis = axis;
                    bestSign = sign;
                    bestCutLength = currentBestCut;
                }
            }
        }

        // If no valid cut was found, or it requires destroying >99% of the cube, disable it
        if (bestAxis == -1 || bestFraction >= 0.99f)
        {
            cube.SetActive(false);
            return;
        }

        // Apply the winning cut
        Vector3 newScale = t.localScale;
        newScale[bestAxis] -= bestCutLength;
        t.localScale = newScale;

        // Shift the center of the cube
        float finalCenterShift = (bestCutLength / 2f) * (-bestSign);
        Vector3 finalLocalOffset = Vector3.zero;
        finalLocalOffset[bestAxis] = finalCenterShift;

        // Apply shift aligned with the cube's current rotation
        t.position += t.rotation * finalLocalOffset;
    }

    // Estimate the volume outside the pyramid before visual clipping.
    private double CalculateSpiralExteriorVolume(GameObject layer,
        double fromY = 0, double toY = 0, bool swapAxes = false,
        double deckLength = 0)
    {
        // Increase sampling resolution for Spurred intersections.
        bool uniqueSpiral = rampMethod == RampMethodType.Spurred && !swapAxes;

        int samplesX = uniqueSpiral ? 2048 : 256;
        int samplesY = uniqueSpiral ? 16 : 8;

        Transform t = layer.transform;
        Vector3 size = t.localScale;
        Vector3 centre = t.position - objParent.transform.position;

        Vector3 axisX = t.right;
        Vector3 axisY = t.up;
        Vector3 axisZ = t.forward;

        // Straight runs along local Z.
        // Keep the integrated width horizontal.
        if (swapAxes)
        {
            size = new Vector3(size.z, size.y, size.x);

            axisX = t.forward;
            axisZ = t.right;
        }

        float tanInc = pyramid_inclination_tg;
        double exteriorWidth = 0.0;

        // EMB6A: Track exterior samples for standard Spiral ramps.
        bool track = rampMethod == RampMethodType.Spiral &&
            exportSpiralEmbankment && optionRamp == 1 &&
            DrawUntilRow && DrawRow >= 0 && !DrawOnlyRow &&
            !DrawUntilTurn && !halfPyramid && maxBlocks <= 0;

        // EMB11B.1: Only inclined Feasible layers receive
        // a positive construction elevation interval.
        bool secondary = rampMethod == RampMethodType.Feasible &&
            optionRamp == 1 && exportFeasibleEmbankment &&
            toY > fromY &&
            !DrawUntilRow && !DrawOnlyRow && !DrawUntilTurn &&
            !halfPyramid && maxBlocks <= 0 &&
            !useKhufuCourseHeights && !useKhafreCourseHeights &&
            blockheight > 0;

        // EMB12E: Track independent Spurred spiral segments.
        bool sp = uniqueSpiral && exportSpurredEmbankment &&
            UseIndependentSpurredSpiral() && blockheight > 0 &&
            !useKhufuCourseHeights && !useKhafreCourseHeights;

        int segment = spurredVolumes.Count - 1;

        if (sp)
        {
            // Use the actual ramp deck endpoints.
            fromY = spurredPath[segment].y;
            toY = spurredPath[segment + 1].y;

            if (spurredPhysical == null)
            {
                int n = spurredPath.Count - 1;
                double topY = spurredPath[n].y;
                int rows = (int)Math.Ceiling(topY / blockheight);

                spiralTop = new double[rows];
                spiralVolume = new double[rows];
                spiralMoment = new double[rows];
                spiralBuild = new double[rows];
                // Store the physical rise above the transfer elevation.
                spurredRise = new double[rows];
                // Initialize the shared construction volume.
                spurredShared = new double[rows];

                spurredPhysical = new double[n, rows];
                spurredAdded = new double[n, rows];

                // Clamp the final course to the actual spiral endpoint.
                for (int k = 0; k < rows; k++)
                    spiralTop[k] = Math.Min(topY,
                        (k + 1) * (double)blockheight);
            }
        }

        track |= secondary || sp;

        // Build physical course boundaries only once.
        if (track && spiralTop == null)
        {
            // Use the full secondary ramp height for Feasible.
            int count = secondary
                ? Math.Max(1, (int)Math.Ceiling(
                    (maxHeightFeasibleSpiralRamp - 0.0001) / blockheight))
                : DrawRow + 1;

            spiralTop = new double[count];
            spiralVolume = new double[count];
            spiralMoment = new double[count];
            spiralBuild = new double[count];
            if (secondary)
                feasibleRiseMoment = new double[count];

            double top = 0;

            for (int k = 0; k < count; k++)
            {
                top += GetBlockHeightForRow(k);
                // Clamp the final course to the secondary ramp limit.
                spiralTop[k] = secondary
                    ? (k == count - 1
                        ? maxHeightFeasibleSpiralRamp
                        : (double)(k + 1) * blockheight)
                    : top;
            }
        }

        // Elementary sampling area.
        double sampleArea = (double)size.x * size.y /
                            (samplesX * samplesY);

        // Assign each exterior sample to its physical course.
        void AddSample(double height, double width)
        {
            if (width <= 0) return;

            double dv = width * sampleArea;

            // EMB16E: Assign exclusive fill to its physical elevation.
            if (lhPhys != null && rampMethod == RampMethodType.Lehner)
            {
                int lhRow = (int)Math.Floor(height / blockheight);

                if (lhRow >= 0 && lhRow < lhPhys.GetLength(1))
                {
                    lhPhys[swapAxes ? 0 : spiralEmbankmentCount + 1,
                        lhRow] += dv;

                    // Preserve the actual elevation of each exterior sample.
                    lhMoment[lhRow] += dv * height;
                }

                return;
            }

            // Keep out-of-range volume separate for validation.
            if (height < 0 ||
                height > spiralTop[spiralTop.Length - 1])
            {
                spiralOutside += dv;
                return;
            }

            int k = System.Array.BinarySearch(spiralTop, height);

            if (k < 0) k = ~k;

            spiralVolume[k] += dv;
            spiralMoment[k] += dv * height;
            // Store the exclusive physical volume of this segment.
            if (sp)
            {
                spurredPhysical[segment, k] += dv;

                // Count only the rise above the straight ramp transfer.
                spurredRise[k] += dv *
                    Math.Max(0, height - MinHeightSpiralRamp);
            }
            // Count only the rise above the transfer level.
            if (secondary)
                feasibleRiseMoment[k] += dv *
                    Math.Max(0, height - MinHeightSpiralRamp);
        }       

        // Find overlapping layers belonging to earlier ramp parts.
        var candidates = new List<(Bounds box, Matrix4x4 inv, Vector3 dir)>();
        var spans = new List<(float lo, float hi)>();

        Vector3 origin = objParent.transform.position;

        // EMB16C: Reuse the intersection calculation for Lehner.
        bool lehner = rampMethod == RampMethodType.Lehner &&
            optionRamp == 1;

        if (rampMethod == RampMethodType.Spurred || lehner)
        {
            Bounds box = layer.GetComponent<Renderer>().bounds;
            // Identify each independently generated embankment.
            int part = lehner
                ? spiralEmbankmentCount
                : spurredVolumes.Count;

            foreach (var old in spurredLayers)
                if (old.part < part && old.box.Intersects(box))
                    candidates.Add((old.box, old.inv,
                        old.inv.MultiplyVector(axisZ)));

            // Preserve geometry before CutAgainstPyramid modifies it.
            spurredLayers.Add((part, box, t.worldToLocalMatrix));
        }

        // Return the width outside the pyramid and previous layers.
        float FreeWidth(Vector3 p, float lower, float upper)
        {
            float half = size.z * 0.5f;
            spans.Clear();

            // Reserve the interval occupied by the pyramid.
            if (upper > lower)
                spans.Add((lower, upper));

            Vector3 world = p + origin;

            foreach (var old in candidates)
            {
                if (old.box.SqrDistance(world) > half * half)
                    continue;

                // Transform the sampling line into the previous cube.
                Vector3 q = old.inv.MultiplyPoint3x4(world);

                float lo = -half;
                float hi = half;

                for (int k = 0; k < 3 && hi > lo; k++)
                    ClipAxis(q[k], old.dir[k], 0.5f, ref lo, ref hi);

                if (hi > lo)
                    spans.Add((lo, hi));
            }

            // Merge occupied intervals to avoid multiple deductions.
            spans.Sort((a, b) => a.lo.CompareTo(b.lo));

            float edge = -half;
            float free = 0f;

            foreach (var span in spans)
            {
                free += Mathf.Max(0f, span.lo - edge);
                edge = Mathf.Max(edge, span.hi);
            }

            float available = free + (half - edge);

            if (lehner)
            {
                // Count only shared fill outside the pyramid.
                float exterior = size.z - Mathf.Max(0f, upper - lower);

                lehnerOverlap += sampleArea *
                    Mathf.Max(0f, exterior - available);
            }

            return available;
        }

        for (int i = 0; i < samplesX; i++)
        {
            float x = ((i + 0.5f) / samplesX - 0.5f) * size.x;

            // Save the accumulated width before sampling this strip.
            double beforeWidth = exteriorWidth;

            for (int j = 0; j < samplesY; j++)
            {
                float y = ((j + 0.5f) / samplesY - 0.5f) * size.y;

                Vector3 p = centre + axisX * x + axisY * y;

                float radius = BaseSize * 0.5f - p.y / tanInc;

                if (radius <= 0f || p.y > Height)
                {
                    // Use the same exclusive width for both calculations.
                    float full = candidates.Count == 0
                        ? size.z
                        : FreeWidth(p, 0f, 0f);

                    exteriorWidth += full;

                    if (track || lhPhys != null) AddSample(p.y, full);

                    continue;                    
                }

                float lower = -size.z * 0.5f;
                float upper = size.z * 0.5f;

                ClipAxis(p.x, axisZ.x, radius, ref lower, ref upper);
                ClipAxis(p.z, axisZ.z, radius, ref lower, ref upper);

                float insideWidth = Mathf.Max(0f, upper - lower);

                // Exclude the pyramid and all previously occupied material.
                float widthNet = candidates.Count == 0 || insideWidth >= size.z
                    ? size.z - insideWidth
                    : FreeWidth(p, lower, upper);

                exteriorWidth += widthNet;

                if (track || lhPhys != null) AddSample(p.y, widthNet);
            }

            // EMB16E: Incremental construction of the four Lehner wraps.
            if (lehner && lhBuild != null && !swapAxes &&
                exteriorWidth > beforeWidth)
            {
                // Ground clipping keeps the upper end fixed.
                double zEnd = Math.Round(toY / blockheight) * blockheight;

                double rise = Math.Round((toY - fromY) / blockheight)
                            * blockheight;

                double dz = rise * Math.Min(1.0, size.x / deckLength)
                          / samplesX;

                double hi = zEnd - (samplesX - 1 - i) * dz;

                LhRange(lhBuild, spiralEmbankmentCount + 1,
                    hi - dz, hi,
                    (exteriorWidth - beforeWidth) * sampleArea);
            }

            // EMB6D.1: Assign each longitudinal strip to its build stage.
            if (track && exteriorWidth > beforeWidth)
            {
                // Exterior volume of the current longitudinal strip.
                double dv = (exteriorWidth - beforeWidth) * sampleArea;

                // EMB11B.1: Distribute each longitudinal strip across
                // the construction courses reached by the ramp deck.
                if (secondary || sp)
                {
                    double z0 = fromY + (toY - fromY) * i / samplesX;

                    double z1 = fromY + (toY - fromY)
                        * (i + 1) / samplesX;

                    int first = Array.BinarySearch(spiralTop, z0);

                    first = first < 0 ? ~first : first + 1;

                    for (int k = first; k < spiralTop.Length; k++)
                    {
                        double lowerY = k == 0 ? 0 : spiralTop[k - 1];

                        double span = Math.Min(z1, spiralTop[k])
                            - Math.Max(z0, lowerY);

                        if (span > 0)
                        {
                            // Allocate the strip proportionally to the construction course.
                            double added = dv * span / (z1 - z0);

                            spiralBuild[k] += added;

                            if (sp)
                            {
                                spurredAdded[segment, k] += added;

                                // Clip the construction strip to the shared ramp interval.
                                double common =
                                    Math.Min(Math.Min(z1, spiralTop[k]), MaxHeightStraightRamp)
                                    - Math.Max(Math.Max(z0, lowerY), MinHeightSpiralRamp);

                                if (common > 0)
                                    spurredShared[k] += dv * common / (z1 - z0);
                            }
                        }

                        if (spiralTop[k] >= z1)
                            break;
                    }

                    // Skip the standard Spiral construction distribution.
                    continue;
                }

                // Actual elevation range of the ramp segment.
                double bottom = buildFirst == 0
                    ? 0
                    : spiralTop[buildFirst - 1];

                double rise = spiralTop[buildLast] - bottom;

                // Recover the original longitudinal position after clipping.
                double dx = (double)size.x / samplesX;

                double start = t.localPosition.x
                    + 0.5 * (spiralDrawLength - size.x);

                // Construction elevations at both ends of the strip.
                double a = bottom + rise * (start + i * dx)
                    / spiralDrawLength;

                double b = bottom + rise * (start + (i + 1) * dx)
                    / spiralDrawLength;

                // Split the strip proportionally across course boundaries.
                for (int k = buildFirst; k <= buildLast; k++)
                {
                    double lo = k == buildFirst
                        ? a
                        : Math.Max(a, spiralTop[k - 1]);

                    double hi = k == buildLast
                        ? b
                        : Math.Min(b, spiralTop[k]);

                    if (hi > lo)
                        spiralBuild[k] += dv * (hi - lo) / (b - a);

                    if (spiralTop[k] >= b)
                        break;
                }
            }
        }

        return exteriorWidth * size.x * size.y / (samplesX * samplesY);
    }

    /// <summary>
    /// Mirrors the entire hierarchy across the X axis mathematically, 
    /// without using negative scale. This preserves correct normals and GPU Instancing.
    /// </summary>
    private void MirrorHierarchyX(Transform parentTransform)
    {
        // Get ALL transforms in the hierarchy (parents, sub-parents, and block nodes)
        Transform[] allTransforms = parentTransform.GetComponentsInChildren<Transform>(true);

        foreach (Transform t in allTransforms)
        {
            // Skip the main parent, we only want to mirror its contents
            if (t == parentTransform) continue;

            // Invert the local X position
            Vector3 localPos = t.localPosition;
            localPos.x *= -1f;
            t.localPosition = localPos;

            // Invert the local rotation across the YZ plane (Mirror X)
            // By negating the Y and Z components of the quaternion, we achieve a perfect mirror rotation.
            Quaternion localRot = t.localRotation;
            t.localRotation = new Quaternion(localRot.x, -localRot.y, -localRot.z, localRot.w);
        }
    }

    // Calculate the straight ramp offsets for both rendering and transport calculations.
    private void GetStraightRampOffsets(float setback, out float faceOffset, out float lateralOffset)
    {
        float width = BaseSize - 2f * setback;
        float rampWidth = holeWideStraightRamp * blockwide;

        // Calculate the distance from the pyramid center to the selected face.
        faceOffset = BaseSize / 2f - setback;

        // Preserve the existing lateral ramp placement.
        lateralOffset = (rampMethod == RampMethodType.Straight ? width : width + 2f * rampWidth)
                * percentageStraightRampPosition;

        // Apply the recessed ramp position used by the Arnold model.
        if (SetBackStraightRamp)
            faceOffset = faceOffset - width + rampWidth;
    }

    #region EMB1 - Straight embankment

    private void ExportStraightEmbankment(int count, double netVolume)
    {
        // Validate the supported Straight configuration.
        if (count <= 0 || netVolume <= 0 || !DrawUntilRow || DrawOnlyRow ||
            DrawUntilTurn || halfPyramid || maxBlocks > 0 ||
            Mathf.Abs(StraightRampYawAngle) > 0.001f ||
            Mathf.Abs(percentageStraightRampPosition) > 0.00001f ||
            RampInclination <= 0 || RampInclination >= PyramidInclination ||
            PyramidInclination >= 90 ||
            SideSlopeAngle <= 0 || SideSlopeAngle > 90)
        {
            Debug.LogWarning("EMB1: unsupported Straight configuration.");
            return;
        }

        // Build the actual horizontal course boundaries.
        var y = new double[count + 1];

        for (int i = 0; i < count; i++)
            y[i + 1] = y[i] + GetBlockHeightForRow(i);

        double h = y[count];

        if (h <= 0 || h > Math.Min(Height, MaxHeightStraightRamp) + 0.001)
        {
            Debug.LogWarning("EMB1: course heights exceed the ramp or pyramid.");
            return;
        }

        // Horizontal section at elevation z:
        // A(z) = a * (h - z) + b * (h - z)^2.
        const double rad = Math.PI / 180.0;

        double slope = Math.Tan(RampInclination * rad);

        double k = 1.0 / slope
            - 1.0 / Math.Tan(PyramidInclination * rad);

        double a = holeWideStraightRamp * (double)blockwide * k;

        double b = k * k * slope
            / Math.Tan(SideSlopeAngle * rad);

        // Analytical volume of the continuous exterior embankment.
        double theoretical = h * h * (a / 2 + b * h / 3);

        if (!(theoretical > 0))
            return;

        // Preserve the original net embankment volume.
        double scale = netVolume / theoretical;

        // Validate the physical parameters used for auxiliary transport.
        if (!(embankmentDensity > 0f) || float.IsInfinity(embankmentDensity) ||
            !(frictionCoef >= 0f) || float.IsInfinity(frictionCoef))
        {
            Debug.LogWarning("EMB2: invalid density or friction coefficient.");
            return;
        }

        // Convert volume to tonnes and volume moments to mechanical work.
        double tonnesPerM3 = embankmentDensity / 1000.0;
        double gravityFactor = (double)embankmentDensity * g / 1e6;

        // Friction work relative to gravitational work.
        double frictionRatio = frictionCoef / slope;

        double Area(double z) =>
            (h - z) * (a + b * (h - z));

        // EMB7: Normalized embankment volume at any construction height.
        double StageVolume(double z) =>
            scale * z * z * (a / 2.0 + b * z / 3.0);

        // Geometric fraction of the lower extension.
        double toeShare = k * slope;

        // Existing inclined running surface.
        double deckWidth = holeWideStraightRamp * (double)blockwide;
        double sinRamp = Math.Sin(RampInclination * rad);

        // Generate the new filename from the existing row CSV.
        string name = Path.GetFileNameWithoutExtension(csvrowname);

        string suffix = name.StartsWith(
            "pyramid_row", StringComparison.OrdinalIgnoreCase)
            ? name.Substring("pyramid_row".Length)
            : "_" + name;

        string path = Path.GetFullPath(
            Path.Combine(dir, "pyramid_embankment" + suffix + ".csv"));

        // Prevent accidental overwriting of existing log files.
        foreach (string original in new[]
            { txtname, csvrowname, csvitername, csvheadway, csvGraniteName })
        {
            if (!string.IsNullOrEmpty(original) &&
                string.Equals(path,
                    Path.GetFullPath(Path.Combine(dir, original)),
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException(
                    "EMB1: output conflicts with an existing log.");
            }
        }

        // Export independent course-by-course results.
        using (var csv = new StreamWriter(path, false))
        {
            csv.WriteLine(
                "Row;Lower (m);Upper (m);Thickness (m);" +
                "Theoretical (m3);Exterior (m3);Cumulative (m3);" +
                "Share (%);Cumulative (%);Mean height (m);" +
                "Moment (m4);Cumulative moment (m4);" +
                "Mass (t);Cumulative mass (t);" +
                "Gravity (MJ);Cumulative gravity (MJ);" +
                "Friction (MJ);Cumulative friction (MJ);" +
                "Total work (MJ);Cumulative work (MJ);" +
                "Stone mass (t);Fill to stone (%);" +
                "Original fixed (min);Original adaptive (min);" +
                "Extra fixed (min);Extra adaptive (min);" +
                "Adjusted fixed (min);Adjusted adaptive (min);" +
                "Cumulative extra fixed (min);Cumulative extra adaptive (min);" +
                "Cumulative adjusted fixed (years);Cumulative adjusted adaptive (years);" +
                "Preparation (min);Compaction (min);" +
                "Overlap fixed (min);Overlap adaptive (min);" +
                "Net stop fixed (min);Net stop adaptive (min);" +
                "EMB4 fixed (min);EMB4 adaptive (min);" +
                "Cumulative stop fixed (min);Cumulative stop adaptive (min);" +
                "Cumulative EMB4 fixed (years);Cumulative EMB4 adaptive (years);" +
                "Dismantling fixed (min);Dismantling adaptive (min);" +
                "Cumulative dismantling fixed (min);Cumulative dismantling adaptive (min);" +
                "Cumulative EMB5 fixed (years);Cumulative EMB5 adaptive (years);" +
                "Added fill (m3);Cumulative added fill (m3);" +
                "Raised span (m3);Toe extension (m3);Head extension (m3);" +
                "Previous deck area (m2)");

            double sum = 0;
            double sumMoment = 0;

            // Initialize cumulative auxiliary and adjusted construction times.
            double extraF = 0;
            double extraA = 0;
            double adjustedF = 0;
            double adjustedA = 0;

            // Initialize cumulative additional stoppage times.
            double stopSumF = 0;
            double stopSumA = 0;

            // Validate preparation, compaction and overlap parameters.
            double prepRate = Math.Max(0.0, embPrepMinPerM3);
            double compRate = Math.Max(0.0, embCompMinPerM3);
            double overlap = Mathf.Clamp01(embOverlap);

            // Convert the dismantling percentage to a transport time factor.
            double removalFactor = Mathf.Clamp(embDismantlingPercent, 0f, 100f) / 100.0;

            // Validate the availability of original HEADWAY data.
            bool hasTimes = showInfoRow && WorkingYearMinutes > 0 &&
                Enumerable.Range(0, count).All(index =>
                    emb3Rows.TryGetValue(index, out var data) &&
                    data.stoneT > 0);

            if (!hasTimes)
                Debug.LogWarning(
                    "EMB3: incomplete HEADWAY data. Time columns left blank.");

            for (int i = 0; i < count; i++)
            {
                double lo = y[i];
                double hi = y[i + 1];
                double mid = (lo + hi) / 2;

                double dz = hi - lo;

                // EMB7: Incremental construction volume.
                double built = StageVolume(hi);
                double added = built - StageVolume(lo);

                // Separate both new longitudinal extensions.
                double ends = StageVolume(dz);
                double toe = ends * toeShare;
                double head = ends - toe;

                // Fill required to raise and widen the existing span.
                double raised = added - ends;

                // Previous inclined surface requiring reconstruction.
                double deckArea = deckWidth * lo / sinRamp;

                // Preserve construction data independently of HEADWAY.
                string buildTail = FormattableString.Invariant(
                    $";{added:F6};{built:F6};{raised:F6};{toe:F6};{head:F6};{deckArea:F6}");

                // Simpson's rule is exact for both A(z) and z*A(z).
                double l = Area(lo);
                double m = 4 * Area(mid);
                double u = Area(hi);

                // Theoretical and normalized exterior volumes.
                double raw = dz * (l + m + u) / 6;
                double v = raw * scale;

                // First moment of volume relative to ground level.
                double moment = scale * dz *
                    (lo * l + mid * m + hi * u) / 6;

                sum += v;
                sumMoment += moment;

                // Calculate auxiliary material mass in tonnes.
                double massT = v * tonnesPerM3;
                double cumulativeMassT = sum * tonnesPerM3;

                // Calculate gravitational work in MJ.
                double gravityMJ = moment * gravityFactor;
                double cumulativeGravityMJ = sumMoment * gravityFactor;

                // Calculate friction work along the inclined ramp.
                double frictionMJ = gravityMJ * frictionRatio;
                double cumulativeFrictionMJ = cumulativeGravityMJ * frictionRatio;

                // Calculate total auxiliary mechanical work.
                double workMJ = gravityMJ + frictionMJ;
                double cumulativeWorkMJ = cumulativeGravityMJ + cumulativeFrictionMJ;

                // Export the original EMB1 geometric data.
                csv.Write(FormattableString.Invariant(
                    $"{i};{lo:F6};{hi:F6};{dz:F6};{raw:F6};{v:F6};{sum:F6};{100 * v / netVolume:F6};{100 * sum / netVolume:F6};{moment / v:F6};{moment:F6};{sumMoment:F6};"));

                // Append EMB2 mass and mechanical work.
                csv.Write(FormattableString.Invariant(
                    $"{massT:F6};{cumulativeMassT:F6};{gravityMJ:F6};{cumulativeGravityMJ:F6};{frictionMJ:F6};{cumulativeFrictionMJ:F6};{workMJ:F6};{cumulativeWorkMJ:F6}"));

                // Preserve EMB1 and EMB2 results if HEADWAY data is unavailable.
                if (!hasTimes)
                {
                    // Preserve all EMB3 and EMB4 columns when HEADWAY is unavailable.
                    csv.WriteLine(new string(';', 30) + buildTail);
                    continue;
                }

                // Retrieve original course mass and construction times.
                var timing = emb3Rows[i];

                // Calculate the auxiliary material mass ratio.
                double ratio = massT / timing.stoneT;

                // Estimate additional transport time at the same mass productivity.
                double df = timing.fixedMin * ratio;
                double da = timing.adaptiveMin * ratio;

                // Calculate adjusted construction time for this course.
                double tf = timing.fixedMin + df;
                double ta = timing.adaptiveMin + da;

                // Accumulate additional and adjusted construction times.
                extraF += df;
                extraA += da;
                adjustedF += tf;
                adjustedA += ta;

                // Preserve the original EMB3 transport columns.
                csv.Write(FormattableString.Invariant(
                    $";{timing.stoneT:F6};{ratio * 100.0:F6};{timing.fixedMin:F6};{timing.adaptiveMin:F6};{df:F6};{da:F6}"));

                // Export EMB3 adjusted construction times.
                csv.Write(FormattableString.Invariant(
                    $";{tf:F6};{ta:F6};{extraF:F6};{extraA:F6};{adjustedF / WorkingYearMinutes:F8};{adjustedA / WorkingYearMinutes:F8}"));

                // Calculate preparation and compaction time for this course.
                double prep = v * prepRate;
                double comp = v * compRate;
                double site = prep + comp;

                // Limit simultaneous work to the available fill transport time.
                double sharedF = Math.Min(df, site * overlap);
                double sharedA = Math.Min(da, site * overlap);

                // Count only additional stoppages beyond EMB3 transport.
                double stopF = site - sharedF;
                double stopA = site - sharedA;

                // Accumulate net additional stoppages.
                stopSumF += stopF;
                stopSumA += stopA;

                // Calculate cumulative construction time including EMB4.
                double yearsF = (adjustedF + stopSumF) / WorkingYearMinutes;
                double yearsA = (adjustedA + stopSumA) / WorkingYearMinutes;

                // Export preparation, compaction and net stoppages.
                csv.Write(FormattableString.Invariant(
                    $";{prep:F6};{comp:F6};{sharedF:F6};{sharedA:F6};{stopF:F6};{stopA:F6}"));

                // Export adjusted course and cumulative construction times.
                csv.Write(FormattableString.Invariant(
                    $";{tf + stopF:F6};{ta + stopA:F6};{stopSumF:F6};{stopSumA:F6};{yearsF:F8};{yearsA:F8}"));

                // EMB5: Apply the same fraction to fill transport only.
                double removalF = extraF * removalFactor;
                double removalA = extraA * removalFactor;

                // Export individual and cumulative dismantling times.
                csv.WriteLine(FormattableString.Invariant(
                    $";{df * removalFactor:F6};{da * removalFactor:F6};{removalF:F6};{removalA:F6};{yearsF + removalF / WorkingYearMinutes:F8};{yearsA + removalA / WorkingYearMinutes:F8}{buildTail}"));
            }
        }
    }

    #endregion

    #region EMB6B - Spiral embankment

    private void ExportSpiralEmbankment(double total)
    {
        // Reject incomplete distributions instead of rescaling them.
        double tolerance = Math.Max(1e-6, spiralNetVolume * 1e-9);

        if (!(total > 0) || spiralOutside > tolerance ||
            Math.Abs(total - spiralNetVolume) > tolerance)
        {
            Debug.LogWarning(
                "EMB6B: incomplete exterior volume. CSV not updated.");
            return;
        }        

        // Reject missing or invalid course slopes.
        if (spiralRunPerRise == null ||
            spiralRunPerRise.Length != spiralVolume.Length ||
            spiralRunPerRise.Any(x => !(x > 0) || double.IsInfinity(x)))
        {
            Debug.LogWarning(
                "EMB6C: incomplete slope data. CSV not updated.");
            return;
        }

        // Verify conservation of the original exterior volume.
        double built = spiralBuild.Sum();

        if (!(Math.Abs(built - total) <= tolerance))
        {
            Debug.LogWarning(
                "EMB6D.1: volume mismatch. CSV not updated.");
            return;
        }

        double buildSum = 0;

        // Preserve the original model and ramp configuration suffix.
        string name = Path.GetFileNameWithoutExtension(csvrowname);

        const string prefix = "pyramid_row";

        string suffix = name.StartsWith(
            prefix, StringComparison.OrdinalIgnoreCase)
            ? name.Substring(prefix.Length)
            : "_" + name;

        string path = Path.GetFullPath(Path.Combine(dir,
            "pyramid_embankment" + suffix + ".csv"));

        // Protect existing simulation logs.
        foreach (string original in new[]
            { txtname, csvrowname, csvitername, csvheadway, csvGraniteName })
        {
            if (!string.IsNullOrEmpty(original) &&
                string.Equals(path,
                    Path.GetFullPath(Path.Combine(dir, original)),
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException(
                    "Output conflicts with an existing log.");
            }
        }

        using (var csv = new StreamWriter(path, false))
        {
            csv.WriteLine(
                "Row;Lower (m);Upper (m);Thickness (m);" +
                "Theoretical (m3);Exterior (m3);Cumulative (m3);" +
                "Share (%);Cumulative (%);Mean height (m);" +
                "Moment (m4);Cumulative moment (m4);" +
                "Mass (t);Cumulative mass (t);" +
                "Gravity (MJ);Cumulative gravity (MJ);" +
                "Friction (MJ);Cumulative friction (MJ);" +
                "Total work (MJ);Cumulative work (MJ);" +
                "Stone mass (t);Fill to stone (%);" +
                "Original fixed (min);Original adaptive (min);" +
                "Extra fixed (min);Extra adaptive (min);" +
                "Adjusted fixed (min);Adjusted adaptive (min);" +
                "Cumulative extra fixed (min);Cumulative extra adaptive (min);" +
                "Cumulative adjusted fixed (years);Cumulative adjusted adaptive (years);" +
                "Added fill (m3);Cumulative added fill (m3);" +
                "Build extra fixed (min);Build extra adaptive (min);" +
                "Delta fixed (min);Delta adaptive (min);" +
                "Cumulative build extra fixed (min);Cumulative build extra adaptive (min);" +
                "Cumulative delta fixed (min);Cumulative delta adaptive (min);" +
                "Cumulative build adjusted fixed (years);Cumulative build adjusted adaptive (years);" +
                "Fronts;Active crews;Preparation (min);Compaction (min);" +
                "Overlap fixed (min);Overlap adaptive (min);" +
                "Net stop fixed (min);Net stop adaptive (min);" +
                "Cumulative stop fixed (min);Cumulative stop adaptive (min);" +
                "Cumulative EMB6E fixed (years);Cumulative EMB6E adaptive (years);" +
                "Dismantling fixed (min);Dismantling adaptive (min);" +
                "Cumulative dismantling fixed (min);Cumulative dismantling adaptive (min);" +
                "Cumulative EMB6F fixed (years);Cumulative EMB6F adaptive (years)");

            double sum = 0;
            double sumMoment = 0;

            // EMB6C: Mass and mechanical work conversion factors.
            double tonnesPerM3 = embankmentDensity / 1000.0;
            double gravityFactor = (double)embankmentDensity * g / 1e6;

            // Accumulated horizontal travel and friction work.
            double run = 0;
            double sumFriction = 0;

            // EMB6D: Accumulated auxiliary transport times.
            double extraF = 0, extraA = 0;
            double adjustedF = 0, adjustedA = 0;

            // EMB6D.2: Accumulated construction-stage transport times.
            double buildExtraF = 0, buildExtraA = 0;

            // EMB6E: Preparation and compaction parameters.
            double prepRate = Math.Max(0.0, embPrepMinPerM3);
            double compRate = Math.Max(0.0, embCompMinPerM3);
            double overlap = Mathf.Clamp01(embOverlap);

            // Accumulated net construction stoppages.
            double stopSumF = 0, stopSumA = 0;

            // EMB6F: Dismantling time relative to uphill fill transport.
            double removalFactor = Mathf.Clamp(
                embDismantlingPercent, 0f, 100f) / 100.0;

            // Accumulated dismantling times.
            double removalSumF = 0, removalSumA = 0;

            // Validate the original HEADWAY measurements.
            bool hasTimes = showInfoRow && WorkingYearMinutes > 0 &&
                Enumerable.Range(0, spiralVolume.Length).All(index =>
                    emb3Rows.TryGetValue(index, out var data) &&
                    data.stoneT > 0);

            if (!hasTimes)
                Debug.LogWarning(
                    "EMB6D: incomplete HEADWAY data. Time columns left blank.");

            for (int i = 0; i < spiralVolume.Length; i++)
            {
                // Physical course boundaries.
                double lo = i == 0 ? 0 : spiralTop[i - 1];
                double hi = spiralTop[i];

                // Use the original EMB6A measurements.
                double v = spiralVolume[i];
                double moment = spiralMoment[i];

                sum += v;
                sumMoment += moment;

                // Mean physical height of the exterior material.
                string mean = v > 0
                    ? FormattableString.Invariant(
                        $"{moment / v:F6}")
                    : "";

                // Leave theoretical volume empty for Spiral.
                csv.Write(FormattableString.Invariant(
                    $"{i};{lo:F6};{hi:F6};{hi - lo:F6};;{v:F6};{sum:F6}"));

                csv.Write(FormattableString.Invariant(
                    $";{100 * v / total:F6};{100 * sum / total:F6};{mean};{moment:F6};{sumMoment:F6}"));

                // EMB6C: Integrate horizontal travel across variable slopes.
                double ratio = spiralRunPerRise[i];

                // Include previous courses and the current partial rise.
                double runMoment = v * run + (moment - lo * v) * ratio;

                // Advance to the upper boundary of this course.
                run += (hi - lo) * ratio;

                // Gravitational work.
                double gravityMJ = moment * gravityFactor;
                double sumGravity = sumMoment * gravityFactor;

                // Friction work along the complete uphill route.
                double frictionMJ = runMoment * gravityFactor * frictionCoef;
                sumFriction += frictionMJ;

                // Export mass and gravitational work.
                csv.Write(FormattableString.Invariant(
                    $";{v * tonnesPerM3:F6};{sum * tonnesPerM3:F6};{gravityMJ:F6};{sumGravity:F6}"));

                // Export friction and total mechanical work.
                csv.Write(FormattableString.Invariant(
                    $";{frictionMJ:F6};{sumFriction:F6};{gravityMJ + frictionMJ:F6};{sumGravity + sumFriction:F6}"));

                // Incremental construction volume for this course.
                double added = spiralBuild[i];

                buildSum += added;

                string buildTail = FormattableString.Invariant(
                    $";{added:F6};{buildSum:F6}");

                // EMB6D: Preserve the CSV structure without HEADWAY data.
                if (!hasTimes)
                {
                    csv.WriteLine(new string(';', 12) + buildTail + new string(';', 28));
                    continue;
                }

                var timing = emb3Rows[i];

                // Calculate the auxiliary fill-to-stone mass ratio.
                double fillRatio = v * tonnesPerM3 / timing.stoneT;

                // Original times already include simultaneous ramps.
                double df = timing.fixedMin * fillRatio;
                double da = timing.adaptiveMin * fillRatio;

                // Adjusted transport time for this course.
                double tf = timing.fixedMin + df;
                double ta = timing.adaptiveMin + da;

                // Accumulate auxiliary and adjusted transport times.
                extraF += df;
                extraA += da;
                adjustedF += tf;
                adjustedA += ta;

                // Export original and additional transport times.
                csv.Write(FormattableString.Invariant(
                    $";{timing.stoneT:F6};{fillRatio * 100:F6};{timing.fixedMin:F6};{timing.adaptiveMin:F6};{df:F6};{da:F6}"));

                // Export adjusted and cumulative transport times.
                csv.Write(FormattableString.Invariant(
                    $";{tf:F6};{ta:F6};{extraF:F6};{extraA:F6};{adjustedF / WorkingYearMinutes:F8};{adjustedA / WorkingYearMinutes:F8}{buildTail}"));

                // EMB6D.2: Use the actual fill added during this construction stage.
                double buildRatio = added * tonnesPerM3 / timing.stoneT;

                // Original HEADWAY times already include simultaneous ramps.
                double bf = timing.fixedMin * buildRatio;
                double ba = timing.adaptiveMin * buildRatio;

                // Accumulate construction-stage transport times.
                buildExtraF += bf;
                buildExtraA += ba;

                // Compare construction-stage and physical distributions.
                double deltaF = buildExtraF - extraF;
                double deltaA = buildExtraA - extraA;

                // Replace the physical penalty without counting it twice.
                double buildYearsF = (adjustedF + deltaF) / WorkingYearMinutes;
                double buildYearsA = (adjustedA + deltaA) / WorkingYearMinutes;

                // Export individual transport times and differences.
                csv.Write(FormattableString.Invariant(
                    $";{bf:F6};{ba:F6};{bf - df:F6};{ba - da:F6}"));

                // Export cumulative transport times and adjusted working years.
                csv.Write(FormattableString.Invariant(
                    $";{buildExtraF:F6};{buildExtraA:F6};{deltaF:F6};{deltaA:F6};{buildYearsF:F8};{buildYearsA:F8}"));

                // EMB6E: Determine available crews and active fronts.
                int fronts = Math.Max(1, timing.fronts);
                int crews = Mathf.Clamp(spiralFillCrews, 1, fronts);

                // Each crew completes one front before moving to another.
                int batches = (fronts + crews - 1) / crews;

                // Assume equal fill distribution among active fronts.
                double criticalVolume = added / fronts * batches;

                // Elapsed preparation and compaction times.
                double prep = criticalVolume * prepRate;
                double comp = criticalVolume * compRate;
                double site = prep + comp;

                // Overlap site work with construction-stage fill transport.
                double sharedF = Math.Min(bf, site * overlap);
                double sharedA = Math.Min(ba, site * overlap);

                // Count only the remaining construction stoppage.
                double stopF = site - sharedF;
                double stopA = site - sharedA;

                // Accumulate net stoppages.
                stopSumF += stopF;
                stopSumA += stopA;

                // Total working years including construction stoppages.
                double yearsF = buildYearsF + stopSumF / WorkingYearMinutes;
                double yearsA = buildYearsA + stopSumA / WorkingYearMinutes;

                // Export crew allocation and overlapping times.
                csv.Write(FormattableString.Invariant(
                    $";{fronts};{crews};{prep:F6};{comp:F6};{sharedF:F6};{sharedA:F6}"));

                // Export net stoppages and cumulative working years.
                csv.Write(FormattableString.Invariant(
                    $";{stopF:F6};{stopA:F6};{stopSumF:F6};{stopSumA:F6};{yearsF:F8};{yearsA:F8}"));

                // EMB6F: Estimate dismantling time from construction-stage transport.
                // Uphill transport already includes simultaneous ramps.
                // Additional batches account for limited crew availability.
                double removalF = bf * removalFactor * batches;
                double removalA = ba * removalFactor * batches;

                // Accumulate dismantling times.
                removalSumF += removalF;
                removalSumA += removalA;

                // Add dismantling after construction without further overlap.
                double finalYearsF = yearsF + removalSumF / WorkingYearMinutes;
                double finalYearsA = yearsA + removalSumA / WorkingYearMinutes;

                // Export individual and cumulative dismantling times.
                csv.WriteLine(FormattableString.Invariant(
                    $";{removalF:F6};{removalA:F6};{removalSumF:F6};{removalSumA:F6};{finalYearsF:F8};{finalYearsA:F8}"));
            }
        }
    }

    #endregion

    private void ExportIEREmbankment()
    {
        try
        {
            string folder = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));

            string path = Path.Combine(folder,
                "pyramid_embankment_IER.csv");

            // Protect existing simulation reports.
            foreach (string original in new[]
            { txtname, csvrowname, csvitername, csvheadway, csvGraniteName })
            {
                if (!string.IsNullOrEmpty(original) &&
                    string.Equals(path,
                        Path.GetFullPath(Path.Combine(folder, original)),
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new IOException(
                        "IER output conflicts with an existing log.");
                }
            }

            // Validate course continuity before replacing the report.
            for (int i = 0; i < ierEmbankmentRows.Count; i++)
            {
                if (ierEmbankmentRows[i].row != i)
                {
                    Debug.LogWarning(
                        "EMB10A: Incomplete course sequence.");
                    return;
                }
            }

            double cumulativeStone = 0.0;
            double cumulativeFill = 0.0;

            // EMB10B: Accumulate horizontal travel and mechanical work.
            double completedRun = 0.0;
            double sumMassT = 0.0, sumGravityMJ = 0.0, sumFrictionMJ = 0.0;

            // EMB10C: Validate HEADWAY data before calculating transport times.
            bool hasTimes = showInfoRow && WorkingYearMinutes > 0 &&
                ierEmbankmentRows.All(r =>
                    emb3Rows.TryGetValue(r.row, out var t) &&
                    t.stoneT > 0 && t.fronts > 0);

            double extraF = 0, extraA = 0, adjustedF = 0, adjustedA = 0;

            // EMB10E: Removal time relative to uphill leveling fill transport.
            double removalFactor = Mathf.Clamp(
                embDismantlingPercent, 0f, 100f) / 100.0;

            // EMB10D: Preparation and compaction of incremental leveling wedges.
            double prepRate = Math.Max(0.0, embPrepMinPerM3);
            double compRate = Math.Max(0.0, embCompMinPerM3);
            double overlap = Mathf.Clamp01(embOverlap);

            double stopSumF = 0.0, stopSumA = 0.0;

            if (!hasTimes)
                Debug.LogWarning("EMB10C: Missing HEADWAY data. Time columns left blank.");

            using (var csv = new StreamWriter(path, false))
            {
                csv.WriteLine(
                    "Row;Lower (m);Upper (m);Thickness (m);" +
                    "Gross stone (m3);Cumulative stone (m3);" +
                    "Physical ramps;Ramp width (m);" +
                    "Horizontal run (m);Fill per ramp (m3);" +
                    "Leveling fill (m3);Cumulative fill (m3);" +
                    "Fill to stone (%);Cumulative fill to stone (%);" +
                    "Fill centroid height (m);Mean horizontal haul (m);" +
                    "Mass (t);Cumulative mass (t);" +
                    "Gravity (MJ);Cumulative gravity (MJ);" +
                    "Friction (MJ);Cumulative friction (MJ);" +
                    "Total work (MJ);Cumulative work (MJ);" +
                    "Fill up ramps;Original fixed (min);Original adaptive (min);" +
                    "Extra fixed (min);Extra adaptive (min);" +
                    "Adjusted fixed (min);Adjusted adaptive (min);" +
                    "Cumulative extra fixed (min);Cumulative extra adaptive (min);" +
                    "Cumulative adjusted fixed (years);Cumulative adjusted adaptive (years);" +
                    "Removal fixed (min);Removal adaptive (min);" +
                    "Cumulative removal fixed (min);Cumulative removal adaptive (min);" +
                    "With removal fixed (years);With removal adaptive (years);" +
                    "Active crews;Preparation (min);Compaction (min);" +
                    "Overlap fixed (min);Overlap adaptive (min);" +
                    "Net stop fixed (min);Net stop adaptive (min);" +
                    "Cumulative stop fixed (min);Cumulative stop adaptive (min);" +
                    "Final fixed (years);Final adaptive (years)");

                for (int i = 0; i < ierEmbankmentRows.Count; i++)
                {
                    var current = ierEmbankmentRows[i];

                    double upper = current.lower + current.thickness;

                    int ramps = 0;
                    double width = 0.0;
                    double run = 0.0;
                    double fillPerRamp = 0.0;

                    // Assign each wedge to its destination course.
                    if (i > 0)
                    {
                        var previous = ierEmbankmentRows[i - 1];

                        ramps = previous.ramps;
                        width = previous.width;
                        run = previous.run;

                        fillPerRamp = 0.5 * run
                            * previous.thickness * width;
                    }

                    double fill = fillPerRamp * ramps;

                    cumulativeStone += current.stone;
                    cumulativeFill += fill;

                    // EMB10B: Calculate the centroid of the leveling wedge.
                    double meanHeight = 0.0, meanRun = 0.0;

                    if (fill > 0.0)
                    {
                        var source = ierEmbankmentRows[i - 1];

                        // The wedge thickens uphill.
                        meanHeight = source.lower + source.thickness / 3.0;
                        meanRun = completedRun + 2.0 * run / 3.0;
                    }

                    // Advance once per course, regardless of parallel ramps.
                    completedRun += run;

                    // Calculate mass in tonnes and mechanical work in MJ.
                    double massT = fill * embankmentDensity / 1000.0;
                    double gravityMJ = massT * g * meanHeight / 1000.0;
                    double frictionMJ = massT * g * frictionCoef * meanRun / 1000.0;

                    // Accumulate auxiliary transport quantities.
                    sumMassT += massT;
                    sumGravityMJ += gravityMJ;
                    sumFrictionMJ += frictionMJ;

                    double ratio = current.stone > 0.0
                        ? 100.0 * fill / current.stone : 0.0;

                    double cumulativeRatio = cumulativeStone > 0.0
                        ? 100.0 * cumulativeFill / cumulativeStone : 0.0;

                    csv.Write(FormattableString.Invariant(
                        $"{current.row};{current.lower:F6};{upper:F6};{current.thickness:F6};{current.stone:F6};{cumulativeStone:F6};{ramps};{width:F6};{run:F6};{fillPerRamp:F6};{fill:F6};{cumulativeFill:F6};{ratio:F6};{cumulativeRatio:F6}"));

                    // EMB10B: Append auxiliary mass and work to the current CSV row.
                    csv.Write(FormattableString.Invariant(
                        $";{meanHeight:F6};{meanRun:F6};{massT:F6};{sumMassT:F6};{gravityMJ:F6};{sumGravityMJ:F6};{frictionMJ:F6};{sumFrictionMJ:F6};{gravityMJ + frictionMJ:F6};{sumGravityMJ + sumFrictionMJ:F6}"));

                    // EMB10C: Preserve the CSV structure when timing data is unavailable.
                    if (!hasTimes)
                    {
                        csv.WriteLine(new string(';', 28));
                        continue;
                    }

                    // Use the incoming segment for fill and the current course for stone.
                    var stone = emb3Rows[i];
                    var haul = emb3Rows[Math.Max(0, i - 1)];

                    int up = massT > 0 ? haul.fronts : 0;

                    // Scale the original transport time by the auxiliary mass ratio.
                    double share = massT / haul.stoneT;

                    double df = haul.fixedMin * share;
                    double da = haul.adaptiveMin * share;

                    // Add auxiliary transport to the original course duration.
                    double tf = stone.fixedMin + df;
                    double ta = stone.adaptiveMin + da;

                    extraF += df;
                    extraA += da;
                    adjustedF += tf;
                    adjustedA += ta;

                    csv.Write(FormattableString.Invariant(
                        $";{up};{stone.fixedMin:F6};{stone.adaptiveMin:F6};{df:F6};{da:F6}"));

                    csv.Write(FormattableString.Invariant(
                        $";{tf:F6};{ta:F6};{extraF:F6};{extraA:F6};{adjustedF / WorkingYearMinutes:F8};{adjustedA / WorkingYearMinutes:F8}"));

                    // EMB10E: Remove only the temporary leveling material.
                    // Permanent stone support is already part of the pyramid.
                    double removalF = extraF * removalFactor;
                    double removalA = extraA * removalFactor;

                    csv.Write(FormattableString.Invariant(
                        $";{df * removalFactor:F6};{da * removalFactor:F6};{removalF:F6};{removalA:F6};{(adjustedF + removalF) / WorkingYearMinutes:F8};{(adjustedA + removalA) / WorkingYearMinutes:F8}"));

                    // EMB10D: One crew per physical ramp.
                    // Only the new leveling wedge requires preparation.
                    double prep = fillPerRamp * prepRate;
                    double comp = fillPerRamp * compRate;
                    double site = prep + comp;

                    // Avoid double-counting work performed during fill transport.
                    double sharedF = Math.Min(df, site * overlap);
                    double sharedA = Math.Min(da, site * overlap);

                    // Calculate additional waiting time.
                    double stopF = site - sharedF;
                    double stopA = site - sharedA;

                    stopSumF += stopF;
                    stopSumA += stopA;

                    // Include stone transport, leveling, removal and net stops.
                    double yearsF = (adjustedF + removalF + stopSumF) / WorkingYearMinutes;
                    double yearsA = (adjustedA + removalA + stopSumA) / WorkingYearMinutes;

                    // Export incremental and cumulative site operations.
                    csv.Write(FormattableString.Invariant(
                        $";{ramps};{prep:F6};{comp:F6};{sharedF:F6};{sharedA:F6}"));

                    csv.WriteLine(FormattableString.Invariant(
                        $";{stopF:F6};{stopA:F6};{stopSumF:F6};{stopSumA:F6};{yearsF:F8};{yearsA:F8}"));
                }
            }

            Debug.Log($"EMB10A: Courses={ierEmbankmentRows.Count}, " +
                $"Gross stone={cumulativeStone:F3} m³, " +
                $"Leveling fill={cumulativeFill:F3} m³");

            // EMB10B: Report total auxiliary transport requirements.
            Debug.Log(FormattableString.Invariant(
                $"EMB10B: Mass={sumMassT:F3} t, Gravity={sumGravityMJ:F3} MJ, Friction={sumFrictionMJ:F3} MJ, Total={sumGravityMJ + sumFrictionMJ:F3} MJ"));

            // EMB10C: Report auxiliary transport penalties.
            if (hasTimes)
                Debug.Log(FormattableString.Invariant(
                    $"EMB10C: Extra fixed={extraF:F2} min, adaptive={extraA:F2} min, adjusted fixed={adjustedF / WorkingYearMinutes:F6} years, adaptive={adjustedA / WorkingYearMinutes:F6} years"));

            // EMB10E: Report total leveling material removal time.
            if (hasTimes)
                Debug.Log(FormattableString.Invariant(
                    $"EMB10E: Removal fixed={extraF * removalFactor:F2} min, adaptive={extraA * removalFactor:F2} min"));

            // EMB10D: Report cumulative additional waiting time.
            if (hasTimes)
                Debug.Log(FormattableString.Invariant(
                    $"EMB10D: Net stops fixed={stopSumF:F2} min, adaptive={stopSumA:F2} min"));

            Debug.Log("EMB10A: CSV exported to " + path);
        }
        catch (Exception ex)
        {
            Debug.LogError("EMB10A: " + ex.Message);
        }
    }

    #region EMB11A.2 - Feasible straight embankment

    private void ExportFeasibleStraight(
        double h, double angle, double w, double net,
        double halfThickness)
    {
        if (!SetBackStraightRamp ||
            Mathf.Abs(StraightRampYawAngle) > 0.001f ||
            Mathf.Abs(percentageStraightRampPosition) > 0.00001f ||
            !(h > 0 && net > 0 && w > 0 &&
              angle > 0 && angle < PyramidInclination &&
              PyramidInclination < 90 &&
              SideSlopeAngle > 0 && SideSlopeAngle <= 90))
        {
            throw new InvalidOperationException(
                "Unsupported recessed ramp.");
        }

        const double rad = Math.PI / 180;

        double p = 1 / Math.Tan(PyramidInclination * rad);
        double t = 1 / Math.Tan(angle * rad);

        double b = Math.Sin(angle * rad) /
            (3 * Math.Tan(SideSlopeAngle * rad));

        // Recessed ramp reach beyond the pyramid base at each stage.
        double Reach(double z) =>
            Math.Max(0, (t + p) * z + w - BaseSize);

        double r = Reach(h);
        double peak = r / (t - p);

        if (!(peak > 0 && peak <= h))
            throw new InvalidOperationException(
                "Invalid exterior height.");

        // Normalize the smooth profile to the measured clipped volume.
        double Shape(double x) =>
            x * x * (w / 2 + b * x);

        double scale = net / Shape(r);

        // EMB11A.3: Estimate interior leveling and permanent support.
        if (useKhufuCourseHeights || useKhafreCourseHeights)
            throw new InvalidOperationException(
                "Constant course heights required.");

        // Intersect the underside of the deck with the pyramid face.
        double sn = Math.Sin(angle * rad);
        double cs = Math.Cos(angle * rad);

        double deckHigh = h - halfThickness * cs;
        double deckLow = peak - halfThickness / (cs - p * sn);

        // Mean leveling thickness over the stepped masonry.
        double gap = 0.5 * (blockheight + blockwide / t);

        if (!(deckHigh > deckLow && deckLow >= gap && gap > 0))
            throw new InvalidOperationException(
                "Invalid interior profile.");

        // Interior volume above elevation z under the deck.
        double Above(double z)
        {
            double u = Math.Max(0, deckHigh - z);
            double l = Math.Max(0, deckLow - z);

            return w * t * (u * u - l * l) / 2;
        }

        double fillSum = 0;
        double supportSum = 0;

        // EMB11A.4: Validate the physical parameters.
        if (!(embankmentDensity > 0) ||
            float.IsInfinity(embankmentDensity) ||
            !(frictionCoef >= 0) ||
            float.IsInfinity(frictionCoef))
            throw new InvalidOperationException(
                "EMB11A.4: invalid density or friction.");

        double tonnes = embankmentDensity / 1000.0;
        double gravity = (double)embankmentDensity * g / 1e6;
        double ratio = frictionCoef * t;

        double extSum = 0;
        double levSum = 0;

        // First moment of exterior volume above z (m4).
        double ExteriorMoment(double z)
        {
            double x = Math.Max(0, r - z * (t - p));

            return scale * (z * Shape(x) +
                x * x * x * (w / 6 + b * x / 4) / (t - p));
        }

        // First moment of leveling fill above z (m4).
        double LevelMoment(double z)
        {
            double u = Math.Max(0, deckHigh - z);
            double l = Math.Max(0, deckLow - z);

            double ug = Math.Max(0, u - gap);
            double lg = Math.Max(0, l - gap);

            return z * (Above(z) - Above(z + gap)) +
                w * t * (u * u * u - l * l * l - ug * ug * ug + lg * lg * lg) / 6;
        }

        // Calculate mass, gravitational work and friction work.
        string Energy(double v, double total,
            double moment, double sum)
        {
            double lift = gravity * moment;
            double drag = lift * ratio;
            double work = gravity * sum * (1 + ratio);

            return FormattableString.Invariant(
                $";{v * tonnes:F6};{total * tonnes:F6};{lift:F6};{drag:F6};{lift + drag:F6};{work:F6}");
        }

        // Generate consistent CSV column names.
        string Header(string name) =>
            $";{name} mass (t);Cumulative {name} mass (t)" +
            $";{name} gravity (MJ);{name} friction (MJ)" +
            $";{name} work (MJ);Cumulative {name} work (MJ)";

        var lines = new List<string>
            {
                "Row;Lower (m);Upper (m);" +
                "Exterior (m3);Cumulative exterior (m3);" +
                "Added fill (m3);Cumulative added fill (m3);" +
                "Leveling (m3);Cumulative leveling (m3);" +
                "Permanent support estimate (m3);Cumulative support (m3);" +
                "Auxiliary (m3);Cumulative auxiliary (m3)" +
                Header("Exterior") +
                Header("Leveling") +
                Header("Auxiliary") +
                ";Exterior fixed (min);Exterior adaptive (min)" +
                ";Leveling fixed (min);Leveling adaptive (min)" +
                ";Haul fixed (min);Haul adaptive (min)" +
                ";Cumulative fixed (min);Cumulative adaptive (min)" +
                ";Extra fixed (years);Extra adaptive (years)" +
                ";Preparation (min);Compaction (min)" +
                ";Overlap fixed (min);Overlap adaptive (min)" +
                ";Stop fixed (min);Stop adaptive (min)" +
                ";Haul plus stop fixed (min);Haul plus stop adaptive (min)" +
                ";Cumulative stop fixed (min);Cumulative stop adaptive (min)" +
                ";Cumulative haul plus stop fixed (years);Cumulative haul plus stop adaptive (years)" +
                ";Exterior removal fixed (min);Exterior removal adaptive (min)" +
                ";Cumulative removal fixed (min);Cumulative removal adaptive (min)" +
                ";Straight auxiliary fixed (years);Straight auxiliary adaptive (years)"
            };

        double lo = 0;
        double physical = 0;
        double built = 0;

        // EMB11A.5: Match the export loop's final course tolerance.
        int count = (int)Math.Ceiling((h - 0.0001) / blockheight);

        // Check that all required HEADWAY records are available.
        bool hasTimes = showInfoRow && WorkingYearMinutes > 0 &&
            Enumerable.Range(0, count).All(i =>
                emb3Rows.TryGetValue(i, out var data) &&
                data.stoneT > 0 &&
                data.fixedMin > 0 &&
                data.adaptiveMin > 0);

        double extraF = 0;
        double extraA = 0;

        // EMB11A.6: Site preparation and compaction parameters.
        double prepRate = Math.Max(0.0, embPrepMinPerM3);
        double compRate = Math.Max(0.0, embCompMinPerM3);
        double overlap = Mathf.Clamp01(embOverlap);

        double stopSumF = 0;
        double stopSumA = 0;

        // EMB11A.7: Exterior embankment dismantling factor.
        double removalFactor = Mathf.Clamp(
            embDismantlingPercent, 0f, 100f) / 100.0;

        double removalSumF = 0;
        double removalSumA = 0;

        if (!hasTimes)
            Debug.LogWarning(
                "EMB11A.5: incomplete HEADWAY data. Time columns left blank.");

        for (int i = 0; lo < h; i++)
        {
            double hi = lo + GetBlockHeightForRow(i);

            if (!(hi > lo))
                throw new InvalidOperationException(
                    "Invalid course.");

            // Clamp the last course to the actual ramp height.
            if (hi >= h - 0.0001)
                hi = h;

            // Final exterior volume below the current elevation.
            double below = net - scale *
                Shape(Math.Max(0, r - hi * (t - p)));

            // Exterior volume required at this construction stage.
            double stage = hi == h
                ? net
                : scale * Shape(Reach(hi));

            // Exclude permanent masonry from auxiliary material.
            double support = Above(lo + gap) - Above(hi + gap);

            // Calculate the leveling material within this course.
            double fill = hi <= deckLow - gap ? 0 :
                Math.Max(0, Above(lo) - Above(hi) - support);

            fillSum += fill;
            supportSum += support;

            string tail = FormattableString.Invariant(
                $";{fill:F6};{fillSum:F6};{support:F6};{supportSum:F6};{below - physical + fill:F6};{below + fillSum:F6}");

            // Use physical volumes only.
            // Added fill is a separate time distribution.
            double vExt = below - physical;

            double ext = vExt > 0
                ? ExteriorMoment(lo) - ExteriorMoment(hi)
                : 0;

            double lev = fill > 0
                ? LevelMoment(lo) - LevelMoment(hi)
                : 0;

            extSum += ext;
            levSum += lev;

            // Exterior embankment.
            tail += Energy(vExt, below, ext, extSum);

            // Interior leveling fill.
            tail += Energy(fill, fillSum, lev, levSum);

            // Total auxiliary material excluding permanent masonry.
            tail += Energy(vExt + fill, below + fillSum,
                ext + lev, extSum + levSum);

            // EMB11A.5: Calculate auxiliary hauling time by course.
            if (hasTimes)
            {
                var timing = emb3Rows[i];

                // Lane capacity is already included in the stone times.
                double perF = timing.fixedMin / timing.stoneT;
                double perA = timing.adaptiveMin / timing.stoneT;

                // Use construction increments, not final exterior slices.
                double extT = (stage - built) * tonnes;

                // Include interior leveling only.
                double levT = fill * tonnes;

                // Combined auxiliary hauling time.
                double df = (extT + levT) * perF;
                double da = (extT + levT) * perA;

                extraF += df;
                extraA += da;

                tail += FormattableString.Invariant(
                    $";{extT * perF:F6};{extT * perA:F6};{levT * perF:F6};{levT * perA:F6};{df:F6};{da:F6};{extraF:F6};{extraA:F6};{extraF / WorkingYearMinutes:F8};{extraA / WorkingYearMinutes:F8}");             

                // EMB11A.6: One shared work front for both fill types.
                double placed = (stage - built) + fill;

                double prep = placed * prepRate;
                double comp = placed * compRate;
                double site = prep + comp;

                // Only site work outside the hauling window adds delay.
                double sharedF = Math.Min(df, site * overlap);
                double sharedA = Math.Min(da, site * overlap);

                // Calculate a single additional stoppage per course.
                double stopF = site - sharedF;
                double stopA = site - sharedA;

                stopSumF += stopF;
                stopSumA += stopA;

                // Cumulative auxiliary time including hauling and stoppages.
                double yearsF = (extraF + stopSumF) / WorkingYearMinutes;
                double yearsA = (extraA + stopSumA) / WorkingYearMinutes;

                tail += FormattableString.Invariant(
                    $";{prep:F6};{comp:F6};{sharedF:F6};{sharedA:F6};{stopF:F6};{stopA:F6}");

                tail += FormattableString.Invariant(
                    $";{df + stopF:F6};{da + stopA:F6};{stopSumF:F6};{stopSumA:F6};{yearsF:F8};{yearsA:F8}");

                // EMB11A.7: Allocate removal to the stage that supplied
                // the exterior fill. Interior leveling remains in place.
                double removalF = extT * perF * removalFactor;
                double removalA = extT * perA * removalFactor;

                removalSumF += removalF;
                removalSumA += removalA;

                // Total auxiliary time including hauling, stops and removal.
                double auxF = yearsF + removalSumF / WorkingYearMinutes;
                double auxA = yearsA + removalSumA / WorkingYearMinutes;

                tail += FormattableString.Invariant(
                    $";{removalF:F6};{removalA:F6};{removalSumF:F6};{removalSumA:F6};{auxF:F8};{auxA:F8}");
            }
            else
            {
                // Preserve the CSV structure without HEADWAY data.
                tail += new string(';', 28);
            }

            lines.Add(FormattableString.Invariant(
                $"{i};{lo:F6};{hi:F6};{below - physical:F6};{below:F6};{stage - built:F6};{stage:F6}{tail}"));

            physical = below;
            built = stage;
            lo = hi;
        }

        string path = Path.Combine(Application.dataPath,
            "..", "pyramid_embankment_feasible.csv");

        // Validate the integrated interior volumes before exporting.
        double expected = w * t * (deckHigh - deckLow) * gap;

        if (Math.Abs(fillSum - expected) > 1e-6 ||
            Math.Abs(supportSum - Above(gap)) > 1e-6)
        {
            throw new InvalidOperationException(
                "EMB11A.3: interior volume mismatch.");
        }        

        // Validate the integrated moments against analytical centroids.
        double meanExt = peak * (w / 6 + b * r / 4)
            / (w / 2 + b * r);

        double meanLev = (deckHigh + deckLow - gap) / 2;

        if (Math.Abs(extSum - net * meanExt) > 1e-5 ||
            Math.Abs(levSum - fillSum * meanLev) > 1e-5)
        {
            throw new InvalidOperationException(
                "EMB11A.4: moment mismatch.");
        }

        Debug.Log($"EMB11A.3: leveling={fillSum:F3}, " +
            $"support={supportSum:F3}, " +
            $"auxiliary={net + fillSum:F3} m3");

        // Report auxiliary hauling mass and mechanical work.
        double factor = gravity * (1 + ratio);

        Debug.Log($"EMB11A.4: mass={(net + fillSum) * tonnes:F3} t, " +
            $"exterior={extSum * factor:F3} MJ, " +
            $"leveling={levSum * factor:F3} MJ, " +
            $"total={(extSum + levSum) * factor:F3} MJ");

        // Report the additional hauling time.
        if (hasTimes)
            Debug.Log($"EMB11A.5: fixed={extraF:F2} min, " +
                $"adaptive={extraA:F2} min, " +
                $"extra years={extraF / WorkingYearMinutes:F6} / " +
                $"{extraA / WorkingYearMinutes:F6}");

        // Report additional stoppages and total auxiliary time.
        if (hasTimes)
            Debug.Log($"EMB11A.6: stop fixed={stopSumF:F2} min, " +
                $"adaptive={stopSumA:F2} min, " +
                $"haul + stop (years)=" +
                $"{(extraF + stopSumF) / WorkingYearMinutes:F6} / " +
                $"{(extraA + stopSumA) / WorkingYearMinutes:F6}");

        // Report exterior removal and permanently retained leveling.
        if (hasTimes)
            Debug.Log($"EMB11A.7: exterior={net:F2} m3, " +
                $"retained leveling={fillSum:F2} m3, " +
                $"removal fixed={removalSumF:F2} min, " +
                $"adaptive={removalSumA:F2} min");

        File.WriteAllLines(path, lines);
    }

    #endregion

    #region EMB11B.1 - Feasible secondary spiral embankment

    private void ExportFeasibleSpiral()
    {
        double physical = spiralVolume.Sum();
        double built = spiralBuild.Sum();

        double tol = Math.Max(1e-6, spiralNetVolume * 1e-9);

        // Validate both distributions against the measured volume.
        if (!(spiralNetVolume > 0 &&
              spiralOutside <= tol &&
              Math.Abs(physical - spiralNetVolume) <= tol &&
              Math.Abs(built - spiralNetVolume) <= tol))
        {
            throw new InvalidOperationException(
                $"Net={spiralNetVolume:F6}, " +
                $"physical={physical:F6}, " +
                $"built={built:F6}, " +
                $"outside={spiralOutside:F6}");
        }

        var lines = new List<string>
        {
            "Row;Lower (m);Upper (m);" +
            "Exterior (m3);Cumulative exterior (m3);" +
            "Added fill (m3);Cumulative added fill (m3);" +
            "Corner exterior (m3);Cumulative corner exterior (m3);" +
            "Corner added (m3);Cumulative corner added (m3)" +
            Header("Segment") +
            Header("Corner") +
            Header("Combined") +
            ";Lower fixed (min);Lower adaptive (min)" +
            ";Upper fixed (min);Upper adaptive (min)" +
            ";Overlap fixed (min);Overlap adaptive (min)" +
            ";Extra fixed (min);Extra adaptive (min)" +
            ";Cumulative fixed (min);Cumulative adaptive (min)" +
            ";Extra fixed (years);Extra adaptive (years)" +
            ";Preparation (min);Compaction (min)" +
            ";Site during haul fixed (min);Site during haul adaptive (min)" +
            ";Site during Straight fixed (min);Site during Straight adaptive (min)" +
            ";Stop fixed (min);Stop adaptive (min)" +
            ";Cumulative stop fixed (min);Cumulative stop adaptive (min)" +
            ";Haul plus stop fixed (years);Haul plus stop adaptive (years)" +
            ";Segment removal fixed (min);Segment removal adaptive (min)" +
            ";Corner removal fixed (min);Corner removal adaptive (min)" +
            ";Cumulative removal fixed (min);Cumulative removal adaptive (min)" +
            ";Spiral auxiliary fixed (years);Spiral auxiliary adaptive (years)"
        };

        // EMB11B.3: Physical parameters for both hauling stages.
        double transfer = MinHeightSpiralRamp;

        double angle = useStraightRampInclination
            ? StraightRampInclination
            : RampInclination;

        if (!(angle > 0 && angle < 90 &&
              transfer >= 0 &&
              transfer <= MaxHeightStraightRamp &&
              feasibleSpiralGradient > 0 &&
              embankmentDensity > 0 && frictionCoef >= 0))
        {
            throw new InvalidOperationException(
                "EMB11B.3: invalid hauling parameters.");
        }

        double tonnes = embankmentDensity / 1000.0;
        double gravity = (double)embankmentDensity * g / 1e6;

        // Work per cubic metre up to the transfer level.
        double straightFactor = gravity * transfer *
            (1 + frictionCoef / Math.Tan(angle * Math.PI / 180));

        // Work per cubic metre and metre of additional rise.
        double spiralFactor = gravity *
            (1 + frictionCoef * 100.0 / feasibleSpiralGradient);

        string Header(string name) =>
            $";{name} mass (t);Cumulative {name} mass (t)" +
            $";{name} Straight (MJ);{name} Spiral (MJ)" +
            $";{name} work (MJ);Cumulative {name} work (MJ)";

        string Energy(double v, double sumV,
            double moment, ref double total)
        {
            double first = v * straightFactor;
            double second = moment * spiralFactor;

            total += first + second;

            return FormattableString.Invariant(
                $";{v * tonnes:F6};{sumV * tonnes:F6};{first:F6};{second:F6};{first + second:F6};{total:F6}");
        }

        double segmentWork = 0;
        double cornerWork = 0;
        double combinedWork = 0;

        var cornerRise = new double[spiralTop.Length];

        // EMB11B.2: Separate physical and construction distributions.
        var corner = new double[spiralTop.Length];
        var cornerBuild = new double[spiralTop.Length];

        double w = feasibleSpiralWidth;
        double slope = pyramid_inclination_tg;

        // Integrated exterior area of a square corner support.
        double Profile(double depth)
        {
            double d = depth / slope;

            return depth * d * (w - d / 3.0);
        }

        // Integrate positive rise over the support profile.
        double Rise(double z, double bottom)
        {
            double cut = Math.Max(0, transfer - bottom);

            if (z <= cut)
                return 0;

            double Primitive(double u) =>
                u * u * u / slope *
                (2 * w / 3 - u / (4 * slope))
                + (bottom - transfer) * Profile(u);

            return Primitive(z) - Primitive(cut);
        }

        foreach (var s in feasibleSupports)
        {
            double depth = s.top - s.bottom;

            if (s.index < 0 || s.index >= spiralTop.Length ||
                !(depth > 0 && depth <= w * slope &&
                  s.bottom >= 0 &&
                  s.top <= spiralTop[s.index] + 0.0001))
            {
                throw new InvalidOperationException(
                    "EMB11B.2: invalid support geometry.");
            }

            // Charge the full support when the landing is completed.
            cornerBuild[s.index] += s.volume;

            // Normalize the physical profile to the measured exterior volume.
            double scale = s.volume / Profile(depth);
            double previous = 0;
            double previousRise = 0;

            for (int k = 0; k <= s.index; k++)
            {
                double z = Math.Min(depth,
                    Math.Max(0, spiralTop[k] - s.bottom));

                double current = Profile(z);

                corner[k] += scale * (current - previous);

                // Accumulate the volume-weighted rise of each support.
                double currentRise = Rise(z, s.bottom);

                cornerRise[k] += scale * (currentRise - previousRise);

                previousRise = currentRise;

                previous = current;
            }
        }

        double cornerSum = 0;
        double buildSum = 0;

        // Validate both support distributions independently.
        if (feasibleSupports.Count != feasibleCornerCount ||
            Math.Abs(corner.Sum() - feasibleCornerVolume) > tol ||
            Math.Abs(cornerBuild.Sum() - feasibleCornerVolume) > tol)
        {
            throw new InvalidOperationException(
                "EMB11B.2: support volume mismatch.");
        }

        double sum = 0;
        double added = 0;

        // EMB11B.4B: Match the stone route at the base of each course.
        int last = 0;

        while (last + 1 < spiralTop.Length &&
               UsesStraightTransport((float)spiralTop[last]))
            last++;

        bool hasTimes = showInfoRow && useStephenMassLimits &&
            WorkingYearMinutes > 0 && last >= 0 &&
            stephenLanesAboveTransition > 0 &&
            feasibleSecondarySpiralMaxMass > 0 &&
            feasiblePlatformMaxMass > 0 &&
            pullingSpeedRampMetersPerSecond > 0 &&
            Enumerable.Range(0, last + 1).All(k =>
                emb3Rows.TryGetValue(k, out var d) &&
                d.stoneT > 0 &&
                d.fixedMin > 0 &&
                d.adaptiveMin > 0);

        double extraF = 0;
        double extraA = 0;

        // EMB11B.5: Site preparation and compaction parameters.
        double prepRate = Math.Max(0.0, embPrepMinPerM3);
        double compRate = Math.Max(0.0, embCompMinPerM3);
        double overlap = Mathf.Clamp01(embOverlap);

        double stopSumF = 0;
        double stopSumA = 0;

        // EMB11B.6: Dismantling relative to uphill transport.
        double removalFactor = Mathf.Clamp(
            embDismantlingPercent, 0f, 100f) / 100.0;

        double removalSumF = 0;
        double removalSumA = 0;

        // Reserve only the unused part of the Straight stone window.
        (double haul, double stone, double stop) SiteTime(
            double site, double upperMin,
            double extraMin, double window)
        {
            // Site work performed during upper fill transport.
            double haul = Math.Min(upperMin, site * overlap);

            // Deduct the window already used by upper transport.
            double used = Math.Max(0, upperMin - extraMin);
            double free = Math.Max(0, window - used);

            // Remaining site work performed during stone transport.
            double stone = Math.Min(site - haul, free);

            // Only unfinished site work causes an additional stop.
            return (haul, stone, site - haul - stone);
        }

        if (!hasTimes)
            Debug.LogWarning(
                "EMB11B.4: missing Straight throughput or Stephen parameters.");

        // Continuous bulk haul rate on the upper route.
        // Return fixed and adaptive minutes per tonne.
        (double fixedRate, double adaptiveRate) UpperRate(double z)
        {
            double kg = z > Height * 0.8f
                ? feasiblePlatformMaxMass
                : feasibleSecondarySpiralMaxMass;

            double theta = Math.Atan(feasibleSpiralGradient / 100.0);
            double baseAngle = 7 * Math.PI / 180;

            // Reference pulling force per worker, divided by gravity.
            double pull = massBlock *
                (Math.Sin(baseAngle) + 0.2 * Math.Cos(baseAngle)) / 24;

            double men = Math.Ceiling(kg *
                (Math.Sin(theta) + frictionCoef * Math.Cos(theta))
                / pull);

            // Feasible uses two workers per row.
            double length = Math.Ceiling(men / 2) * 1.5;

            double footprint = length + sledgeLength + dynamicBuffer;

            double min = MinHeadway * footprint /
                (18 + sledgeLength + dynamicBuffer);

            double gap = Math.Max(dynamicBuffer,
                bufferMin + teamBufferFactor * (length - 1));

            double limit = (length - 1 + sledgeLength + gap) /
                (60 * pullingSpeedRampMetersPerSecond);

            double adaptive = Math.Min(MaxHeadway,
                min + z / Height * (MaxHeadway - min));

            double capacity = kg * stephenLanesAboveTransition / 1000.0;

            return (
                Math.Max(limit, AverageHeadway) / capacity,
                Math.Max(limit, adaptive) / capacity);
        }

        for (int i = 0; i < spiralTop.Length; i++)
        {
            double lo = i == 0 ? 0 : spiralTop[i - 1];

            sum += spiralVolume[i];
            added += spiralBuild[i];

            cornerSum += corner[i];
            buildSum += cornerBuild[i];

            // Inclined spiral segments.
            string tail = Energy(spiralVolume[i], sum,
                feasibleRiseMoment[i], ref segmentWork);

            // Horizontal landing supports.
            tail += Energy(corner[i], cornerSum,
                cornerRise[i], ref cornerWork);

            // Combined auxiliary material.
            tail += Energy(spiralVolume[i] + corner[i],
                sum + cornerSum,
                feasibleRiseMoment[i] + cornerRise[i],
                ref combinedWork);

            // EMB11B.4: Transport the incremental construction mass.
            if (hasTimes)
            {
                double mass = (spiralBuild[i] + cornerBuild[i]) * tonnes;

                // Preserve the last Straight throughput after transition.
                var lower = emb3Rows[Math.Min(i, last)];

                // Calculate the independent upper Spiral throughput.
                var upper = UpperRate(lo);

                double lf = mass * lower.fixedMin / lower.stoneT;
                double la = mass * lower.adaptiveMin / lower.stoneT;

                double uf = mass * upper.fixedRate;
                double ua = mass * upper.adaptiveRate;

                // Upper crews can work while stone continues on Straight.
                double windowF = i <= last ? lower.fixedMin : 0;
                double windowA = i <= last ? lower.adaptiveMin : 0;

                // Avoid double counting consecutive hauling stages.
                double df = Math.Max(lf, uf - windowF);
                double da = Math.Max(la, ua - windowA);

                extraF += df;
                extraA += da;

                tail += FormattableString.Invariant(
                    $";{lf:F6};{la:F6};{uf:F6};{ua:F6};{lf + uf - df:F6};{la + ua - da:F6}");

                tail += FormattableString.Invariant(
                    $";{df:F6};{da:F6};{extraF:F6};{extraA:F6};{extraF / WorkingYearMinutes:F8};{extraA / WorkingYearMinutes:F8}");

                // EMB11B.5: One work front for the segment
                // and its landing support.
                double placed = spiralBuild[i] + cornerBuild[i];

                double prep = placed * prepRate;
                double comp = placed * compRate;

                // Calculate independent fixed and adaptive stoppages.
                var fixedSite = SiteTime(prep + comp, uf, df, windowF);
                var adaptiveSite = SiteTime(prep + comp, ua, da, windowA);

                stopSumF += fixedSite.stop;
                stopSumA += adaptiveSite.stop;

                // Export preparation, compaction and both overlap sources.
                tail += FormattableString.Invariant(
                    $";{prep:F6};{comp:F6};{fixedSite.haul:F6};{adaptiveSite.haul:F6};{fixedSite.stone:F6};{adaptiveSite.stone:F6}");

                // Export additional stops and cumulative auxiliary years.
                tail += FormattableString.Invariant(
                    $";{fixedSite.stop:F6};{adaptiveSite.stop:F6};{stopSumF:F6};{stopSumA:F6};{(extraF + stopSumF) / WorkingYearMinutes:F8};{(extraA + stopSumA) / WorkingYearMinutes:F8}");

                // EMB11B.6: Both hauling stages operate concurrently during removal.
                // No stone transport window is available during dismantling.
                double removalF = Math.Max(lf, uf) * removalFactor;
                double removalA = Math.Max(la, ua) * removalFactor;

                // Allocate one removal charge by construction volume.
                double share = placed > 0
                    ? cornerBuild[i] / placed
                    : 0;

                double cornerF = removalF * share;
                double cornerA = removalA * share;

                // Accumulate total dismantling time.
                removalSumF += removalF;
                removalSumA += removalA;

                // Total auxiliary time including hauling, stops and removal.
                double auxF = (extraF + stopSumF + removalSumF)
                    / WorkingYearMinutes;

                double auxA = (extraA + stopSumA + removalSumA)
                    / WorkingYearMinutes;

                // Export segment and corner dismantling separately.
                tail += FormattableString.Invariant(
                    $";{removalF - cornerF:F6};{removalA - cornerA:F6};{cornerF:F6};{cornerA:F6}");

                tail += FormattableString.Invariant(
                    $";{removalSumF:F6};{removalSumA:F6};{auxF:F8};{auxA:F8}");
            }
            else
            {
                // Preserve the CSV structure without HEADWAY data.
                tail += new string(';', 32);
            }

            lines.Add(FormattableString.Invariant(
                $"{i};{lo:F6};{spiralTop[i]:F6};{spiralVolume[i]:F6};{sum:F6};{spiralBuild[i]:F6};{added:F6};{corner[i]:F6};{cornerSum:F6};{cornerBuild[i]:F6};{buildSum:F6}{tail}"));
        }

        // Validate the combined mechanical work.
        if (!(Math.Abs(combinedWork - segmentWork - cornerWork) < 1e-6))
        {
            throw new InvalidOperationException(
                "EMB11B.3: work mismatch.");
        }

        // Report auxiliary mass and hauling work.
        Debug.Log($"EMB11B.3: mass={(sum + cornerSum) * tonnes:F3} t, " +
            $"segments={segmentWork:F3}, " +
            $"corners={cornerWork:F3}, " +
            $"total={combinedWork:F3} MJ");

        // Report additional transport time after shared-route overlap.
        if (hasTimes)
            Debug.Log($"EMB11B.4: fixed={extraF:F2} min, " +
                $"adaptive={extraA:F2} min, " +
                $"years={extraF / WorkingYearMinutes:F6} / " +
                $"{extraA / WorkingYearMinutes:F6}");

        // Report additional site delays and total auxiliary time.
        if (hasTimes)
            Debug.Log($"EMB11B.5: stops={stopSumF:F2} / {stopSumA:F2} min, " +
                $"haul + stops={(extraF + stopSumF) / WorkingYearMinutes:F6} / " +
                $"{(extraA + stopSumA) / WorkingYearMinutes:F6} years");

        // Report dismantling and total secondary ramp auxiliary time.
        if (hasTimes)
            Debug.Log($"EMB11B.6: removal={removalSumF:F2} / " +
                $"{removalSumA:F2} min, " +
                $"Spiral years=" +
                $"{(extraF + stopSumF + removalSumF) / WorkingYearMinutes:F6} / " +
                $"{(extraA + stopSumA + removalSumA) / WorkingYearMinutes:F6}");

        File.WriteAllLines(
            Path.Combine(Application.dataPath, "..",
                "pyramid_embankment_feasible_spiral.csv"),
            lines);

        Debug.Log($"EMB11B.1: segments={spiralEmbankmentCount}, " +
            $"rows={spiralTop.Length}, " +
            $"physical={physical:F6}, " +
            $"built={built:F6}, " +
            $"outside={spiralOutside:F6}");

        // Report the independent corner support distributions.
        Debug.Log($"EMB11B.2: supports={feasibleSupports.Count}, " +
            $"physical={cornerSum:F6}, " +
            $"built={buildSum:F6}, " +
            $"combined={sum + cornerSum:F6} m3");
    }

    #endregion

    #region EMB12A - Spurred embankment volumes

    private void ExportSpurredVolumes()
    {
        // One straight ramp plus all independent spiral segments.
        if (spurredPath.Count < 2 ||
            spurredVolumes.Count != spurredPath.Count)
        {
            throw new InvalidOperationException(
                "Incomplete Spurred geometry.");
        }

        var lines = new List<string>
    {
        "Part;Gross (m3);Exterior (m3);Drawn (m3)"
    };

        double total = 0;

        foreach (var part in spurredVolumes)
        {
            if (!(part.gross > 0 &&
                  part.outside >= 0 &&
                  part.outside <= part.gross + 1e-5))
            {
                throw new InvalidOperationException(
                    "Invalid volume: " + part.name);
            }

            total += part.outside;

            lines.Add(FormattableString.Invariant(
                $"{part.name};{part.gross:F6};{part.outside:F6};{part.drawn:F6}"));
        }

        // Each exterior region belongs to the first part that covers it.
        EmbankmentVolume = (float)total;

        double straight = spurredVolumes[0].outside;

        Debug.Log($"EMB12A: segments={spurredVolumes.Count - 1}, " +
            $"Straight={straight:F2}, " +
            $"Spiral={total - straight:F2}, " +
            $"sum={total:F2} m3");

        File.WriteAllLines(
            Path.Combine(Application.dataPath, "..",
                "pyramid_embankment_spurred_parts.csv"),
            lines);
    }

    // EMB16E: Export Lehner physical and incremental volumes.
    private void ExportLehner(double h, Func<double, double> stage)
    {
        int n = lhPhys.GetLength(1);
        int end = (int)Math.Round(h / blockheight);

        double net = 0;
        double prev = 0;
        double full = stage(h);

        for (int k = 0; k < n; k++)
            net += lhPhys[0, k];

        if (!(full > 0 && net > 0 && end > 0 && end <= n))
            throw new InvalidOperationException(
                "Invalid Straight profile.");

        // Normalize progressive construction to the exclusive volume.
        for (int k = 1; k <= end; k++)
        {
            double v = k == end
                ? net
                : net * stage(h * k / end) / full;

            lhBuild[0, k - 1] = v - prev;
            prev = v;
        }

        var lines = new List<string>
    {
        "Row;StraightPhys;W1Phys;W2Phys;W3Phys;W4Phys;SupportPhys;" +
        "StraightAdded;W1Added;W2Added;W3Added;W4Added;SupportAdded;" +
        "Phys;Added;CumPhys;CumAdded;MeanHeight_m;Mass_t;CumMass_t;" +
        "Straight_MJ;Transfer_MJ;W1_MJ;W2_MJ;W3_MJ;W4_MJ;Work_MJ;CumWork_MJ"
    };

        double cp = 0, ca = 0;
        double[] diff = new double[6];

        // EMB16F: Auxiliary mass and mechanical work.
        double totalMJ = 0;

        double tonnes = embankmentDensity / 1000.0;
        double factor = (double)embankmentDensity * g / 1e6;

        // Validate density, friction and effective inclinations.
        if (!(tonnes > 0 && frictionCoef >= 0) ||
            lhCot.Any(x => !(x > 0) || double.IsInfinity(x)))
            throw new InvalidOperationException(
                "Invalid Lehner haul profile.");

        // EMB16G: Validate the original hauling parameters.
        double haulF = 0, haulA = 0;

        // EMB16H: Preparation, compaction and net stoppages.
        double stopF = 0, stopA = 0;

        double prepRate = Math.Max(0.0, embPrepMinPerM3);
        double compRate = Math.Max(0.0, embCompMinPerM3);
        double overlap = Mathf.Clamp01(embOverlap);

        // EMB16I: Dismantling allowance based on uphill hauling only.
        double removal = Mathf.Clamp(
            embDismantlingPercent, 0f, 100f) / 100.0;

        // Store independent removal operations by component and course.
        var jobs = new List<(
            int part, int course, double vol,
            double fix, double adapt)>();

        bool timed = WorkingYearMinutes > 0 &&
            Enumerable.Range(0, n).All(k =>
                spurredRates.TryGetValue(k, out var rate) &&
                rate.kg > 0 &&
                rate.lanes > 0 &&
                rate.fixedGap > 0 &&
                rate.adaptiveGap > 0);

        if (timed)
        {
            lines[0] +=
                ";AddedMass_t;Payload_kg;Lanes;TripsEq" +
                ";FixedGap_min;AdaptiveGap_min" +
                ";HaulF_min;HaulA_min" +
                ";CumHaulF_min;CumHaulA_min" +
                ";CumHaulF_yr;CumHaulA_yr" +
                ";Prep_min;Comp_min;OverlapF_min;OverlapA_min" +
                ";StopF_min;StopA_min;CumStopF_min;CumStopA_min" +
                ";CumHaulStopF_yr;CumHaulStopA_yr" +
                ";RemovalF_min;RemovalA_min" +
                ";CumRemovalF_min;CumRemovalA_min" +
                ";AuxF_yr;AuxA_yr";
        }
        else
        {
            Debug.LogWarning(
                "EMB16G: Missing HEADWAY data. Check showInfoRow and working year.");
        }

        for (int k = 0; k < n; k++)
        {
            double p = 0, a = 0;
            var row = new List<double>();

            for (int j = 0; j < 6; j++)
            {
                row.Add(lhPhys[j, k]);

                p += lhPhys[j, k];
                a += lhBuild[j, k];

                diff[j] += lhPhys[j, k] - lhBuild[j, k];
            }

            for (int j = 0; j < 6; j++)
                row.Add(lhBuild[j, k]);

            cp += p;
            ca += a;

            row.AddRange(new[] { p, a, cp, ca });

            // Calculate the volume-weighted physical elevation.
            double z = p > 0 ? lhMoment[k] / p : 0;

            // Calculate work along each completed or partial segment.
            double SegmentMJ(int s)
            {
                double bottom = s == 0 ? 0 : lhTop[s - 1];

                double rise = Math.Max(0,
                    Math.Min(z, lhTop[s]) - bottom);

                return p * factor * rise *
                    (1 + frictionCoef * lhCot[s]);
            }

            // Include the horizontal transfer only once.
            double transfer = k >= end
                ? p * factor * frictionCoef * lehnerTransfer
                : 0;

            // Separate the contribution of every inclined segment.
            double[] work =
            {
                SegmentMJ(0),
                transfer,
                SegmentMJ(1),
                SegmentMJ(2),
                SegmentMJ(3),
                SegmentMJ(4)
            };

            double mj = work.Sum();

            totalMJ += mj;

            // Export physical height, mass and auxiliary mechanical work.
            row.AddRange(new[] { z, p * tonnes, cp * tonnes });

            row.AddRange(work);

            row.Add(mj);
            row.Add(totalMJ);

            // EMB16G: Transport the incremental construction mass.
            if (timed)
            {
                var rate = spurredRates[k];

                double kg = a * embankmentDensity;

                // Use continuous equivalent trips for divisible bulk fill.
                double trips = kg / rate.kg;

                // Apply the original headways after all physical limits.
                double f = trips * rate.fixedGap / rate.lanes;
                double ad = trips * rate.adaptiveGap / rate.lanes;

                haulF += f;
                haulA += ad;

                // Export independent auxiliary transport times.
                row.AddRange(new[] {
                        kg / 1000.0,
                        rate.kg,
                        rate.lanes,
                        trips,
                        rate.fixedGap,
                        rate.adaptiveGap,
                        f,
                        ad,
                        haulF,
                        haulA,
                        haulF / WorkingYearMinutes,
                        haulA / WorkingYearMinutes
                    });

                // EMB16H: Calculate site work for incremental fill.
                double prep = a * prepRate;
                double comp = a * compRate;
                double site = prep + comp;

                // Limit simultaneous work to available hauling time.
                double sharedF = Math.Min(f, site * overlap);
                double sharedA = Math.Min(ad, site * overlap);

                // Accumulate additional stoppages only.
                double extraF = site - sharedF;
                double extraA = site - sharedA;

                stopF += extraF;
                stopA += extraA;

                row.AddRange(new[] {
                    prep, comp, sharedF, sharedA,
                    extraF, extraA, stopF, stopA,
                    (haulF + stopF) / WorkingYearMinutes,
                    (haulA + stopA) / WorkingYearMinutes
                });

                // EMB16I: Apply dismantling to uphill transport only.
                double rf = f * removal, ra = ad * removal;

                // Accumulate the dismantling allowance.
                double cf = haulF * removal, cad = haulA * removal;

                // Include hauling, net stoppages and dismantling.
                row.AddRange(new[] {
                    rf, ra, cf, cad,
                    (haulF + stopF + cf) / WorkingYearMinutes,
                    (haulA + stopA + cad) / WorkingYearMinutes
                });

                // Separate the transfer support from the Straight ramp.
                for (int part = 0; part < 6; part++)
                {
                    double v = lhBuild[part, k];

                    if (v <= 0) continue;

                    double share = v / a;

                    jobs.Add((part, k, v, rf * share, ra * share));
                }
            }

            if (row.Any(x => !(x >= 0) || double.IsInfinity(x)))
                throw new InvalidOperationException(
                    "Invalid Lehner volume.");

            lines.Add(k + ";" + string.Join(";", row.Select(x =>
                x.ToString("F6",
                    System.Globalization.CultureInfo.InvariantCulture))));
        }

        // Validate each component and the complete embankment.
        if (diff.Any(x => Math.Abs(x) > 0.01) ||
            Math.Abs(cp - spiralNetVolume) > 0.01 ||
            Math.Abs(ca - spiralNetVolume) > 0.01)
            throw new InvalidOperationException(
                "Lehner volume mismatch.");

        string path = Path.GetFullPath(Path.Combine(dir,
            "pyramid_embankment_Lehner.csv"));

        // Independent chronological dismantling schedule.
        string removalPath = Path.GetFullPath(Path.Combine(dir,
            "pyramid_embankment_Lehner_removal.csv"));

        // Protect existing simulation logs.
        foreach (var file in new[]
            { txtname, csvrowname, csvitername, csvheadway, csvGraniteName })
        {
            if (string.IsNullOrEmpty(file)) continue;

            string logPath = Path.GetFullPath(Path.Combine(dir, file));

            if (string.Equals(path, logPath,
                StringComparison.OrdinalIgnoreCase) ||
            (timed && string.Equals(removalPath, logPath,
                StringComparison.OrdinalIgnoreCase)))
                        throw new IOException("Log filename conflict.");
        }    

        File.WriteAllLines(path, lines);

        // EMB16I: Export the chronological removal schedule.
        if (!timed) return;

        var schedule = new List<string> {
    "Order;Part;BuildRow;Volume_m3;" +
    "StartF_min;EndF_min;StartA_min;EndA_min"
};

        string[] names = {
    "Straight", "W1", "W2", "W3", "W4", "Support"
};

        double tf = 0, ta = 0, removed = 0;

        // Keep Straight and the transfer support operational
        // until all four upper wraps have been dismantled.
        foreach (int part in new[] { 4, 3, 2, 1, 5, 0 })
            foreach (var job in jobs
                .Where(x => x.part == part)
                .OrderByDescending(x => x.course))
            {
                schedule.Add(FormattableString.Invariant(
                    $"{schedule.Count};{names[part]};{job.course};{job.vol:F6};{tf:F6};{tf + job.fix:F6};{ta:F6};{ta + job.adapt:F6}"));

                // Schedule consecutive removal operations.
                tf += job.fix;
                ta += job.adapt;
                removed += job.vol;
            }

        // Validate the complete removal volume and duration.
        if (Math.Abs(removed - ca) > 0.0001 ||
            Math.Abs(tf - haulF * removal) > 0.0001 ||
            Math.Abs(ta - haulA * removal) > 0.0001)
            throw new InvalidOperationException(
                "EMB16I: Incomplete removal schedule.");

        File.WriteAllLines(removalPath, schedule);

        Debug.Log(
            $"EMB16I: steps={jobs.Count}, fixed={tf:F3}, adaptive={ta:F3} min");
    }

    // EMB12D: Physical and incremental straight embankment volumes.
    private void ExportSpurredStraight(double h)
    {
        if (useKhufuCourseHeights || useKhafreCourseHeights ||
            !(h > 0 && blockheight > 0 && pyramid_inclination_tg > 0))
            throw new InvalidOperationException("Expected constant courses.");

        bool isLh = rampMethod == RampMethodType.Lehner;
        double p = 1.0 / pyramid_inclination_tg;
        double yaw = StraightRampYawAngle * Math.PI / 180;
        double drift = p * Math.Tan(yaw);

        if (Math.Cos(yaw) <= 0.001)
            throw new InvalidOperationException("Invalid east ramp direction.");

        // Keep the final centreline and move the head along the east face.
        var layers = spurredLayers.Where(x => x.part == (isLh ? 4 : 0))
            .Select(x => x.inv.inverse).ToArray();
        // Calculate exterior volume above elevation z.
        (double volume, double moment) Above(
            double stage, double z, bool building = false)
        {            
            double drop = h - stage;
            double volume = 0, moment = 0;
            const int nx = 32, ny = 8;

            foreach (var m in layers)
            {
                Vector3 d = m.MultiplyVector(Vector3.forward);
                double dv = Math.Abs((double)m.determinant) / (nx * ny);

                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < ny; j++)
                    {
                        Vector3 a = m.MultiplyPoint3x4(new Vector3(
                            (i + 0.5f) / nx - 0.5f,
                            (j + 0.5f) / ny - 0.5f, -0.5f))
                            - objParent.transform.position;

                        double y = a.y - drop;

                        if (y <= z) continue;

                        // Use a continuous toe for intermediate construction stages.
                        double end = (y - z) / -d.y;

                        if (!building)
                            end = Math.Min(1, end);

                        double x = a.x + drop * p;
                        double lateral = a.z - drop * drift;
                        double r = BaseSize * 0.5 - p * y;

                        double lo = 0;
                        double hi = end;

                        // Clip the longitudinal line against all four faces.
                        void Clip(double gap, double rate)
                        {
                            if (rate > 0)
                                hi = Math.Min(hi, gap / rate);
                            else if (rate < 0)
                                lo = Math.Max(lo, gap / rate);
                            else if (gap < 0)
                                hi = 0;
                        }

                        Clip(r - x, d.x + p * d.y);
                        Clip(r + x, -d.x + p * d.y);
                        Clip(r - lateral, d.z + p * d.y);
                        Clip(r + lateral, -d.z + p * d.y);

                        // Integrate the exterior volume and its first vertical moment.
                        double inside = Math.Max(0, hi - lo);

                        volume += dv * (end - inside);

                        if (!building)
                        {
                            moment += dv * (end * (y + d.y * end / 2)
                                - inside * (y + d.y * (lo + hi) / 2));
                        }
                    }
            }

            return (volume, moment);
        }

        // Reuse the progressive Straight construction profile.
        if (isLh)
        {
            ExportLehner(h, y => Above(y, 0, true).volume);
            return;
        }

        double net = spurredVolumes[0].outside;

        // Normalize both distributions to the measured exterior volume.
        // Preserve the complete physical volume and vertical moment.
        var whole = Above(h, 0);

        double raw = whole.volume;
        double profile = Above(h, 0, true).volume;

        if (!(raw > 0 && profile > 0 && net > 0))
            throw new InvalidOperationException("Invalid straight volume.");

        double scale = net / raw;

        var lines = new List<string>
        {
            "Row;Lower (m);Upper (m);Exterior (m3);Cumulative exterior (m3);Added fill (m3);Cumulative added fill (m3)" +
                    SpurredEnergyHeader + SpurredTimeHeader
        };

        double physical = 0;
        double built = 0;
        double low = 0;
        // Initialize cumulative work and remaining vertical moment.
        double totalWork = 0;
        double previousMoment = whole.moment;
        // Initialize cumulative auxiliary hauling times.
        double haulF = 0, haulA = 0;

        // Initialize cumulative straight ramp stoppages.
        double stopF = 0, stopA = 0;

        for (int i = 0; low < h; i++)
        {
            double high = (i + 1) * (double)blockheight;

            // Clamp the final course to the actual ramp height.
            if (high >= h - 0.0001)
                high = h;

            // Final exterior volume below the current elevation.
            // Extract the physical volume and moment of the current course.
            var rest = Above(h, high);

            double below = net - scale * rest.volume;
            double rise = scale * (previousMoment - rest.moment);

            previousMoment = rest.moment;

            // Total material required at the current construction stage.
            double stage = high == h
                ? net
                : net * Above(high, 0, true).volume / profile;

            if (below < physical - 1e-6 || stage < built - 1e-6)
                throw new InvalidOperationException("Non-monotonic volume.");

            lines.Add(FormattableString.Invariant(
                $"{i};{low:F6};{high:F6};{below - physical:F6};{below:F6};{stage - built:F6};{stage:F6}") +
                SpurredEnergy(below - physical, below,
                    rise, 0, false, ref totalWork) +
                SpurredTime(i, stage - built, ref haulF, ref haulA,
                        ref stopF, ref stopA, false, low, high));

            physical = below;
            built = stage;
            low = high;
        }

        File.WriteAllLines(Path.Combine(Application.dataPath, "..",
            "pyramid_embankment_spurred_straight.csv"), lines);

        Debug.Log($"EMB12D: rows={lines.Count - 1}, raw={raw:F3}, physical={physical:F3}, built={built:F3} m3");
    }

    // EMB12E: Export exclusive spiral volumes by course and segment.
    private void ExportSpurredSpiral()
    {
        int n = spurredVolumes.Count - 1;

        if (n < 1 || spurredPhysical == null || spiralOutside > 1e-6)
            throw new InvalidOperationException(
                "Incomplete Spurred distribution.");

        string header =
            "Row;Lower (m);Upper (m);" +
            "Exterior (m3);Cumulative exterior (m3);" +
            "Added fill (m3);Cumulative added fill (m3)";

        // Add physical and incremental columns for each segment.
        for (int s = 0; s < n; s++)
            header += $";S{s} exterior (m3);S{s} added (m3)";

        // Append auxiliary transport columns after all segment columns.
        header += SpurredEnergyHeader + SpurredTimeHeader;

        // Initialize cumulative secondary hauling times.
        double haulF = 0, haulA = 0;

        // Initialize cumulative secondary ramp stoppages.
        double stopF = 0, stopA = 0;

        double totalWork = 0;

        var lines = new List<string> { header };

        double physical = 0;
        double built = 0;
        double low = 0;

        double[] a = new double[n];
        double[] b = new double[n];

        for (int k = 0; k < spiralTop.Length; k++)
        {
            physical += spiralVolume[k];
            built += spiralBuild[k];

            string line = FormattableString.Invariant(
                $"{k};{low:F6};{spiralTop[k]:F6};{spiralVolume[k]:F6};{physical:F6};{spiralBuild[k]:F6};{built:F6}");

            for (int s = 0; s < n; s++)
            {
                a[s] += spurredPhysical[s, k];
                b[s] += spurredAdded[s, k];

                line += FormattableString.Invariant(
                    $";{spurredPhysical[s, k]:F6};{spurredAdded[s, k]:F6}");
            }

            // Deliver all secondary fill through the transfer platform.
            line += SpurredEnergy(
                spiralVolume[k],
                physical,
                spiralVolume[k] * MinHeightSpiralRamp,
                spurredRise[k],
                true,
                ref totalWork);

            // Charge each continuous delivery only once.
            line += SpurredTime(k, spiralBuild[k], ref haulF, ref haulA,
                ref stopF, ref stopA, true, low, spiralTop[k]);

            lines.Add(line);
            low = spiralTop[k];
        }

        // Validate both distributions against EMB12C.
        for (int s = 0; s < n; s++)
        {
            double net = spurredVolumes[s + 1].outside;

            if (!(Math.Abs(a[s] - net) < 1e-5 &&
                  Math.Abs(b[s] - net) < 1e-5))
            {
                throw new InvalidOperationException(
                    $"Volume mismatch in S{s}");
            }
        }

        File.WriteAllLines(
            Path.Combine(Application.dataPath, "..",
                "pyramid_embankment_spurred_spiral.csv"),
            lines);

        Debug.Log($"EMB12E: segments={n}, rows={lines.Count - 1}, physical={physical:F3}, built={built:F3} m3");
    }

    // EMB12F: Volume-weighted rise above the transfer level.
    private double[] spurredRise;

    // Common auxiliary transport columns.
    private const string SpurredEnergyHeader =
        ";Mass (t);Cumulative mass (t);" +
        "Straight (MJ);Transfer (MJ);Spiral (MJ);" +
        "Work (MJ);Cumulative work (MJ)";

    // Calculate auxiliary mechanical work using physical volume moments.
    private string SpurredEnergy(
        double v, double sumV, double straightRise,
        double upperRise, bool spiral, ref double total)
    {
        double angle = useStraightRampInclination
            ? StraightRampInclination
            : RampInclination;

        if (!(angle > 0 && angle < 90 &&
              RampInclination > 0 && RampInclination < 90 &&
              embankmentDensity > 0 && frictionCoef >= 0))
        {
            throw new InvalidOperationException(
                "EMB12F: invalid hauling parameters.");
        }

        double tonnes = embankmentDensity / 1000.0;
        double factor = (double)embankmentDensity * g / 1e6;

        // Mechanical work per cubic metre and metre of rise.
        double Rate(double degrees) =>
            factor * (1 + frictionCoef /
            Math.Tan(degrees * Math.PI / 180));

        // Uphill transport along the straight ramp.
        double first = straightRise * Rate(angle);

        // Apply the horizontal transfer only once.
        double lateral = spiral
            ? v * factor * frictionCoef * spurredTransferDistance
            : 0;

        // Additional rise along the secondary spiral.
        double upper = upperRise * Rate(RampInclination);

        double work = first + lateral + upper;

        total += work;

        return FormattableString.Invariant(
            $";{v * tonnes:F6};{sumV * tonnes:F6};{first:F6};{lateral:F6};{upper:F6};{work:F6};{total:F6}");
    }

    // EMB12G: Auxiliary hauling time columns.
    private const string SpurredTimeHeader =
        ";Added mass (t);Payload (kg);Lanes;Equivalent trips" +
        ";Fixed gap (min);Adaptive gap (min)" +
        ";Fixed haul (min);Adaptive haul (min)" +
        ";Cumulative fixed (min);Cumulative adaptive (min)" +
        ";Fixed haul (years);Adaptive haul (years)" +
        ";Prep (min);Compaction (min)" +
        ";Haul overlap F (min);Haul overlap A (min)" +
        ";Shared stop F (min);Shared stop A (min)" +
        ";Extra stop F (min);Extra stop A (min)" +
        ";Cum stop F (min);Cum stop A (min)" +
        ";Haul plus stop F (years);Haul plus stop A (years)" +
        ";Removal F (min);Removal A (min)" +
        ";Cum removal F (min);Cum removal A (min)" +
        ";Auxiliary F (years);Auxiliary A (years)";

    // Calculate continuous bulk transport using the original HEADWAY.
    private string SpurredTime(
            int row, double added,
            ref double sumF, ref double sumA,
            ref double stopF, ref double stopA,
            bool spiral, double low, double high)
    {
        {
            // Validate the original hauling parameters.
            if (!spurredRates.TryGetValue(row, out var r) ||
                !(r.kg > 0 && r.lanes > 0 &&
                  r.fixedGap > 0 && r.adaptiveGap > 0 &&
                  WorkingYearMinutes > 0))
            {
                if (!double.IsNaN(sumF))
                    Debug.LogWarning(
                        $"EMB12G: missing HEADWAY at row {row}.");

                sumF = sumA = double.NaN;
            }

            // Reject incomplete cumulative timing results.
            if (double.IsNaN(sumF))
                return new string(';', 30);

            // Transport the incremental construction mass.
            double kg = added * embankmentDensity;

            // Use continuous equivalent trips for bulk fill.
            double trips = kg / r.kg;

            // Account for simultaneous lanes and the shared lower route.
            double fixedMin = trips * r.fixedGap / r.lanes;
            double adaptiveMin = trips * r.adaptiveGap / r.lanes;

            sumF += fixedMin;
            sumA += adaptiveMin;

            // EMB12H: Calculate site work from incremental fill.
            double prep = added * Math.Max(0.0, embPrepMinPerM3);
            double comp = added * Math.Max(0.0, embCompMinPerM3);
            double site = prep + comp;

            // Allow site work to overlap with material deliveries.
            double parallel = site * Mathf.Clamp01(embOverlap);

            double hf = Math.Min(fixedMin, parallel);
            double ha = Math.Min(adaptiveMin, parallel);

            // Remaining stoppage after overlapping with transport.
            double sf = site - hf;
            double sa = site - ha;

            double sharedF = 0;
            double sharedA = 0;

            if (!spiral)
            {
                // Reserve only the straight stoppage within the shared interval.
                double span = Math.Min(high, MaxHeightStraightRamp)
                    - Math.Max(low, MinHeightSpiralRamp);

                if (span > 0)
                {
                    double fraction = span / (high - low);

                    spurredStops[row] = (
                        sf * fraction,
                        sa * fraction);
                }
            }
            else if (added > 0 &&
                     spurredStops.TryGetValue(row, out var window))
            {
                // Only shared spiral material can use the straight stoppage.
                double fraction = Math.Min(1.0,
                    spurredShared[row] / added);

                sharedF = Math.Min(window.f, sf * fraction);
                sharedA = Math.Min(window.a, sa * fraction);
            }

            // Avoid counting simultaneous stoppages twice.
            sf -= sharedF;
            sa -= sharedA;

            stopF += sf;
            stopA += sa;

            // Export site work and cumulative auxiliary construction times.
            string tail = FormattableString.Invariant(
                $";{prep:F6};{comp:F6};{hf:F6};{ha:F6};{sharedF:F6};{sharedA:F6};{sf:F6};{sa:F6};{stopF:F6};{stopA:F6};{(sumF + stopF) / WorkingYearMinutes:F8};{(sumA + stopA) / WorkingYearMinutes:F8}");

            // EMB12I: Estimate dismantling from uphill transport only.
            double factor = Mathf.Clamp(
                embDismantlingPercent, 0f, 100f) / 100.0;

            // Dismantling time assigned to this construction course.
            double rf = fixedMin * factor;
            double ra = adaptiveMin * factor;

            // Cumulative dismantling allowance for this ramp.
            double cf = sumF * factor;
            double ca = sumA * factor;

            // Include hauling, effective stoppages and dismantling.
            tail += FormattableString.Invariant(
                $";{rf:F6};{ra:F6};{cf:F6};{ca:F6};{(sumF + stopF + cf) / WorkingYearMinutes:F8};{(sumA + stopA + ca) / WorkingYearMinutes:F8}");

            // Store only construction courses containing auxiliary fill.
            if (added > 0)
                spurredRemoval.Add((spiral, row, added, rf, ra));

            return FormattableString.Invariant(
                $";{kg / 1000:F6};{r.kg:F6};{r.lanes};{trips:F6};{r.fixedGap:F6};{r.adaptiveGap:F6};{fixedMin:F6};{adaptiveMin:F6};{sumF:F6};{sumA:F6};{sumF / WorkingYearMinutes:F8};{sumA / WorkingYearMinutes:F8}") + tail;
        }
    }

    // EMB12I: Store dismantling operations for both ramps.
    private readonly List<(
        bool spiral,
        int row,
        double volume,
        double f,
        double a)>
        spurredRemoval =
        new List<(bool, int, double, double, double)>();

    // Remove the secondary spiral before dismantling the straight ramp.
    private void ExportSpurredRemoval()
    {
        // Validate the complete exclusive exterior volume.
        double expected = spurredVolumes.Sum(x => x.outside);

        if (!(Math.Abs(spurredRemoval.Sum(x => x.volume)
            - expected) < 0.0001))
        {
            throw new InvalidOperationException(
                "EMB12I: incomplete removal schedule.");
        }

        var lines = new List<string>
    {
        "Order;Ramp;Build row;Fill (m3);" +
        "Start F (min);End F (min);" +
        "Start A (min);End A (min)"
    };

        double f = 0;
        double a = 0;

        // Keep the entire straight ramp operational
        // until all secondary spiral fill has been removed.
        foreach (var item in spurredRemoval
            .OrderByDescending(x => x.spiral)
            .ThenByDescending(x => x.row))
        {
            string ramp = item.spiral ? "Spiral" : "Straight";

            lines.Add(FormattableString.Invariant(
                $"{lines.Count};{ramp};{item.row};{item.volume:F6};{f:F6};{f + item.f:F6};{a:F6};{a + item.a:F6}"));

            // Schedule consecutive removal operations.
            f += item.f;
            a += item.a;
        }

        File.WriteAllLines(
            Path.Combine(Application.dataPath, "..",
                "pyramid_embankment_spurred_removal.csv"),
            lines);

        Debug.Log($"EMB12I: steps={lines.Count - 1}, fixed={f:F3}, adaptive={a:F3} min");
    }

    #endregion
}