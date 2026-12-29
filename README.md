# Integrated Edge-Ramp (IER) – Unity Simulation

Parametric reconstruction framework for the Fourth Dynasty pyramids of Khufu (G1) and Khafre (G2)

![Unity simulation screenshot](AdditionalData/Images/UnityPyramid.png)

---

## 📊 Metadata & Citation

**Version:** v1.0.19<br>
**Dataset DOI:** [https://doi.org/10.5281/zenodo.16732345](https://doi.org/10.5281/zenodo.16732345)<br>
**Author:** Vicente Luis Rosell Roig (ORCID: 0009-0003-8857-9706)  
**Affiliation:** Independent Researcher; PhD in Pattern Recognition, Artificial Intelligence and Computer Graphics, Universitat Politècnica de València (UPV), Spain.  

If you use this dataset or code, please cite:  

> Rosell Roig, V.L. (2025). *A computational framework for evaluating an edge-integrated, multi-ramp construction model of the Great Pyramid of Giza* [Data set]. Zenodo. https://doi.org/10.5281/zenodo.16732345

---

## 🔍 Software dependencies

* **Unity 6000** or newer (tested with Unity 6000.2).  
* **C# 9.0** (scripts in `Assets/Scripts`).  
* **Python 3.11** with `numpy`, `pandas`, `matplotlib` (for additional analysis).  
* **SimScale / Code_Aster v15.6.10/MUMPS v5.2.1** (for FEA runs; models exported under `AdditionalData/SimScale/`).  
* **Blender 4.4** (for optional 3D visualization of OBJ exports).  

---

## 🏗️ Available Ramp Construction Methods

**Straight** - Straight external ramp approaching one face (Arnold 1991, Lehner 1997)

**Spiral** - External spiral ramp wrapping around pyramid perimeter (Arnold 1991, Lehner 1997)

**Internal** - Internal spiral ramp within pyramid core (Houdin 2006)

**Integrated** - Edge-integrated ramp using temporarily omitted perimeter courses
- Single helical ramp (baseline)
- 4-ramp parallel configuration
- Adaptive sequence (16→8→4→2→1 ramps)
- Parapet-enhanced safety variant
- Macro-terrace compatible version

**Feasible and Spurred** – Both models by Stephen combine a straight approach with an upper spiral ramp.

**ZigZag** – Alternating runs on one face connect through horizontal landings for 180° turns.

**Lehner** – A straight approach leads to four wrapping segments with configurable slopes.

For comparisons, match the payload, working calendar and course range. The Spiral model also supports the Dunham configuration with a 12.5% grade and a dedicated return ramp.

---

## 📂 File formats

* `.csv` – block-by-row data, headway summaries, Monte Carlo outputs.  
* `.xlsx` – consolidated tables for manuscript figures.  
* `.stl`, `.obj` – 3D meshes of pyramid and ramp geometry.  
* `.mp4` – supplementary videos (course-by-course and ramp sequences).  
* `.zip` – bundled project exports from SimScale.  
* `.cs`  – C# scripts.  
* `.py` – Python.  
* `.ipynb` – Python Notebook.  

---

## 📑 Changelog

* **v1.0.19** – Added ZigZag and Lehner, course-by-course embankment estimates and direct GPU instancing. Improved numerical precision and refined both fixed and adaptive headway calculations.
* **v1.0.14** – Khafre updates.
* **v1.0.11** – Added code updates.
* **v1.0.10** – Added code updates.
* **v1.0.4** – Added code updates.  
* **v1.0.3** – Added refined Monte Carlo tables; Code updates for UI; Images.  
* **v1.0.2** – Added fine mesh FEA run; refined Monte Carlo tables; updated README with workflow diagram.  
* **v1.0.1** – Initial Zenodo deposit, included Unity scenes and CSV tables.  
* **v1.0.0** – Prototype release (internal use only).  

All results in the published Khufu study can be reproduced exactly using the archived Unity project, CSV/Excel tables, and SimScale exports. Earlier versions remain available in the Zenodo record history for transparency

---

## 🏛️ Khafre (G2) Extension

Version 1.0.14 extends the original Khufu (G1) implementation to the
Pyramid of Khafre (G2).

The framework now supports:

- Corner-specific starting ramp elevations
  (`HeightCornerInitialRamp`,
   `HeightCornerInitialRamp2`,
   `HeightCornerInitialRamp3`,
   `HeightCornerInitialRamp4`)
  allowing asymmetric bedrock conditions.

- Optional clockwise or counter-clockwise ramp progression
  (`directionRampsClockwise`).

- Khafre-specific course-height datasets
  (`useKhafreCourseHeights`).

- Adaptive ramp aperture changes at configurable elevations
  (`heightChangeRampConf`,
   `holeHeight2`,
   `holeWide2`).

- Alternative ramp geometries including:
  - Integrated Edge-Ramp (IER)
  - Feasible variants
  - Spurred variants
  - Straight-ramp test configurations

- Configurable straight-ramp parameters:
  `SetBackStraightRamp`,
  `percentageStraightRampPosition`,
  `StraightRampInclination`,
  `StraightRampYawAngle`,
  `MaxHeightStraightRamp`.

These features support the [published Khafre study](https://www.nature.com/articles/s40494-026-03091-5) in *npj Heritage Science*.

---

## 📜 License

* **Code:** MIT License  
* **Data, figures, and documentation:** CC-BY 4.0 

---

**Data & Code availability**
All simulation scripts, block‑by‑row tables and the Unity scene are archived on Zenodo: [https://doi.org/10.5281/zenodo.16732345](https://doi.org/10.5281/zenodo.16732345)

---

## 📂 Project structure

| Path                                  | Description                                                                                                                               |
| ------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------- |
| **Assets/Scenes/SampleScene**         | Main demo scene. Add an empty **GameObject** and attach **GeneratePyramid** (and optional **PyramidSequence**).                           |
| **Assets/Scenes/MultiplePyramides**   | Showcase scene with several pyramids for side‑by‑side comparison/screenshots; each pyramid has its own **GeneratePyramid** configuration. |
| **Assets/Scenes/TerracePyramid**      | Showcase scene with a terrace pyramid for study Müller-Römer F. theory; each terrace has its own **GeneratePyramid** configuration.       |
| **Assets/Scripts/GeneratePyramid.cs** | Core generator: parameters in the Inspector; builds blocks/ramps; CSV logs; OBJ export.                                                   |
| **Assets/Scripts/PyramidSequence.cs** | Step‑by‑step builder/recorder that advances course‑by‑course and optionally saves PNG frames.                                              |
| **Assets/Scripts/PyramidGUIController.cs** | Interactive runtime GUI to control GeneratePyramid during Play Mode.                                                                 |
| **Assets/Prefabs/**                   | Stones, wooden sled, Egyptians, vegetation…                                                                                               |
| **Assets/Materials/**                 | Sandstone, wood, floor, corner, etc.                                                                                                      |
| **AdditionalData/**                   | Companion dataset folder with the files used in the manuscript. Subfolders:`Montecarlo_ramp/`,`SimScale/`,`Tables/`.,`Images/`.,`Videos/`.|
| **Assets/Scripts/PyramidInstanceManager.cs** | GPU-instanced block management for large pyramid models. |
| **Assets/Scripts/FastConstructionEffect.cs** | Accelerated construction visualization and time-lapse effects. |
| **Assets/Scripts/PyramidLogisticsAnimator.cs** | Animation of hauling operations and logistics sequences. |

---

## 🚀 Quick start

1. **Open** the project in **Unity 6000 or newer** and load *SampleScene* **or** *MultiplePyramides*.
2. Add an empty object (e.g., **Pyramid**) and **Add Component → GeneratePyramid**. Press **Play** to build the full model.
3. *(Optional)* For a **course‑by‑course animation**, also add **PyramidSequence** and press **Play**. It will increment rows, clean previous geometry and (if enabled) capture PNGs.

> Tip: Generation happens in **Edit/Play** depending on the toggles; physics updates and screenshots require **Play Mode**.

### About *MultiplePyramides* scene

* Preconfigured with **several pyramids** laid out in the desert for side‑by‑side comparisons (angles, ramp modes, materials).
* Each pyramid is an independent **GeneratePyramid** instance; tweak them separately in the Inspector.
* Ideal for **screenshots**, **performance checks** and **method comparisons**.

---

## 🔧 Key parameters (GeneratePyramid)

| Category              | Variable                                                                                                          | Meaning                                                                                          |
| --------------------- | ----------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------ |
| **Geometry**          | `BaseSize`, `Height`, `PyramidInclination`, `RampInclination`                                                     | Global pyramid and ramp angles/sizes.                                                            |
|                       | `DrawUntilRow`, `DrawOnlyRow`, `DrawRow`, `DrawBlocks`                                                            | Build up to a course, only a course, or a fixed number of outer layers.                          |
|                       | `useKhafreCourseHeights`                                                                                          | Use the Khafre (G2) course-height model instead of the default Khufu (G1) profile.               |
| **Ramp modes**        | `Method16Ramp`, `Method8Ramp`, `Method4Ramp`, `Method2Ramp`, `MethodInsideRamp`                                   | Select 16/8/4/2 edge-ramps and inside/edge variant.                                              |
|                       | `rampMethod` (`RampMethodType`)                                                                                                  | Select alternative ramp families for comparative modelling.                                      |
|                       | `directionRampsClockwise`                                                                                         | Controls clockwise or counter-clockwise progression of the helical ramp system.                  |
| **Corner offsets**    | `HeightCornerInitialRamp`, `HeightCornerInitialRamp2`, `HeightCornerInitialRamp3`, `HeightCornerInitialRamp4`     | Independent starting elevations for each pyramid corner, allowing asymmetric bedrock conditions. |
| **Adaptive ramps**    | `heightChangeRampConf`, `holeHeight2`, `holeWide2`                                                                | Change ramp aperture dimensions above a configurable elevation.                                  |
|                       | `holeWideStraightRamp`                                                                                            | Ramp passage width used by straight-ramp configurations.                                         |
| **Straight ramps**    | `SetBackStraightRamp`, `percentageStraightRampPosition`, `MaxHeightStraightRamp`                                  | Enable and configure external straight-ramp comparison scenarios.                                |
|                       | `StraightRampInclination`, `useStraightRampInclination`, `StraightRampYawAngle`                                   | Straight-ramp inclination and orientation parameters.                                            |
| **Spiral ramps**      | `MinHeightSpiralRamp`                                                                                             | Minimum elevation at which spiral-ramp configurations become active.                             |
| **Visuals**           | `DrawWall`, `DrawFloor`, `DrawWoodenCyl`, `DrawEgyptians`, `DrawGranite`, `DrawCover`, `showRamps`, `halfPyramid` | Rendering toggles for inspection.                                                                |
|                       | `blockManager`, `useGPUInstancing`, `useDirectGPUInstancing`                                                                                | GPU-instanced rendering and block management for large pyramid models.                           |
|                       | `FastConstructionEffect`, `PyramidLogisticsAnimator`                                                              | Construction and logistics animation systems.                                                    |
| **Logging (CSV/TXT)** | `showInfoLevel`, `showInfoLevelTotal`, `showInfoLevelDec`, `showInfoRow`, `showInfoGranite`;                      |                                                                                                  |
|                       | filenames: `csvitername`, `csvrowname`, `csvheadway`, `txtname`, `pyramid_granite`                                | Write iteration, per-row and headway summaries to `/persistentDataPath/…`                        |
| **Headway model**     | `AverageHeadway`, `MinHeadway`, `MaxHeadway`, `WorkingYearMinutes`, `PyramidHeadwayType`                          | Throughput assumptions used in time estimates.                                                   |
| **Export**            | `exportPyramidObj`, `exportCombineMeshes`, `exportSubFolder`, `outputFileName`                                    | OBJ export of the generated meshes (pyramid, ramp).                                              |

---

## 🎞️ Step‑by‑step building & screenshots (PyramidSequence)

Attach **PyramidSequence** to the same GameObject as **GeneratePyramid** to:

* **Advance automatically** one course at a time (`DrawUntilRow`/`DrawRow` are driven for you).
* **Clean & rebuild** between steps so the scene only contains the current state.
* **Capture PNG frames** each step when *Capture* is enabled; set *LapseSeconds* for the delay between captures.
* Optionally point to a specific **Camera**; if empty, it will find the main camera.

This is ideal to render time‑lapses or to verify per‑course geometry and headway CSV outputs match the visual model.

---

## 🏃‍♀️ Recipes

### Adaptive ramp schedule (16 → 8 → 4)

```csharp
var gp = GetComponent<GeneratePyramid>();
gp.Method16Ramp = true;   // early courses
gp.Method8Ramp  = true;    // mid courses
gp.Method4Ramp  = true;    // upper courses
```

### Course‑by‑course capture

```csharp
var ps = GetComponent<PyramidSequence>();
ps.Capture = true;      // save PNG per course
ps.LapseSeconds = 0.5f; // wait between steps
```

---
## 📤 Log export

```csharp
ps.showInfoLevel = true;
ps.showInfoLevelTotal = true;
ps.showInfoLevelDec = true;
ps.showInfoRow = true;
ps.showInfoGranite = true;
```

| File                         | Columns    
| ---------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------- | 
| **pyramid.txt** | Simulation settings, course and iteration summaries, and model diagnostics |
| **pyramid_row.csv**          | Row;blocks;ramp inclination;Ramp length (m);Ramp length total (m);ramp internal inclination iter;ramp height inclination iter;Ramp length (m) iter;distance blocks (Km);distance blocks Ramp (Km);distance blocks Horiz (Km);Sum force blocks (MJ);Sum Vert. force blocks (MJ);Sum Horiz. force blocks (MJ);Vert. force blocks row (MJ);Horiz. force blocks row (MJ);Total force blocks row (MJ);% Decrement blocks;% increase Distance;% increase Force|
| **pyramid_iter.csv**         | Course;Height;blocks;Separation;New base size;Length;Ramp inclination;Start height;% total height;Ramp length (m)|
| **pyramid_headway.csv**      | Row;blocks;up ramps;blocks per ramp;stone-hauling team;fixed headway(min);adaptative headway(min);total time(min);adaptative total time(min);total time(working years);adaptativive total time(working years)|
| **pyramid_granite.csv**      | row;Percentage;Curse heigh(m);ramp slope(degrees);ramp distance(m);horiz distance(m);total blocks;total displacement time (h);setup time (h);total time (h);total (working years);pullers x blocks;total Work (MJ)|

### Embankment reports

Enable the matching Inspector option and keep `showInfoRow` enabled for fixed and adaptive headway estimates. Physical volume describes where the fill sits. Incremental volume describes when crews place it.

| Method | Inspector option | CSV files |
| --- | --- | --- |
| Straight (including Arnold) | `exportStraightEmbankment` | `pyramid_embankment<suffix>.csv` |
| Spiral (including Dunham) | `exportSpiralEmbankment` | `pyramid_embankment<suffix>.csv` |
| Integrated | `exportIEREmbankment` | `pyramid_embankment_IER.csv` |
| Feasible | `exportFeasibleEmbankment` | `pyramid_embankment_feasible.csv`, `pyramid_embankment_feasible_spiral.csv` |
| Spurred | `exportSpurredEmbankment` | `pyramid_embankment_spurred_parts.csv`, `pyramid_embankment_spurred_straight.csv`, `pyramid_embankment_spurred_spiral.csv`, `pyramid_embankment_spurred_removal.csv` |
| ZigZag | `exportZigZagEmbankment` | `pyramid_embankment_zigzag.csv` |
| Lehner | `exportLehnerEmbankment` | `pyramid_embankment_Lehner.csv`, `pyramid_embankment_Lehner_removal.csv` |

Straight and Spiral reuse the suffix of the row log. For example, `pyramid_row_G1.csv` produces `pyramid_embankment_G1.csv`. The `_removal.csv` files list dismantling operations in chronological order.

---

## 📤 OBJ export

Enable `exportPyramidObj` and **Play**. The mesh (optionally combined) is written to:

```
%APPDATA%/…/<Project>/PyramidModels/<outputFileName>.obj
```

Change `exportSubFolder` and `outputFileName` to customise the path.

---

## 📑 Reproducibility

* CSV/TXT logs are created when the *showInfo…* flags are enabled (iteration, per‑row, headway).
* All CAD, meshes and run settings are mirrored on the Zenodo record above.

---

## 📦 Additional data (manuscript dataset)

The repository includes an **AdditionalData/** folder with the inputs/outputs used to build the figures and tables:

* **AdditionalData/Montecarlo/** — batches of parameter sweeps and simulation runs for ramp scenarios.
* **AdditionalData/SimScale/** — exported project files/reports from SimScale runs used for cross‑checks.
* **AdditionalData/Tables/** — CSV/Excel tables referenced in the manuscript (e.g., per‑row counts, headway summaries, Table 1–4 sources).
* [Khufu ramp simulation results](AdditionalData/Tables/Khufu-Ramp-Tests/) — CSV and TXT logs by model, with fixed and adaptive headway estimates and embankment construction times where available.
* **AdditionalData/Images/** — paper generated images.
* **AdditionalData/Videos/** — paper timelapse videos: 1-Ramp, 4-Ramp and Adaptative Ramp System.

These files mirror the archive on Zenodo so reviewers can reproduce every number in the paper.

### 🔗 Public SimScale projects

For transparency, the SimScale setup used for cross‑checks is shared publicly:

* **piramide\_keops\_4\_rampas** — [https://www.simscale.com/projects/alux/pyramid_keops_4_ramps/]

*(Exports of these projects are also mirrored under `AdditionalData/SimScale/`.)*
Note: project may require login (free).

---

## 📐 Geometric Registration & Error Budget

- **Source Data**: Canonical dimensions from Lehner (2008) with ±0.3m uncertainty
- **Control Points**: Base corners, apex position from literature
- **Propagated Errors**: ±1.2% in ramp lengths, ±0.8° in turn elevations
- **Validation**: Compared against McKenzie (2016) course height data (RMS: 0.42m)

---

## Dependencies
All Python dependencies are listed in the requirements.txt file. To create the necessary environment, navigate to the repository's root directory and run:

pip install -r requirements.txt

---

## 📚 Related Research

### Published article – Khufu (Keops)

Rosell Roig, V.L. (2026)

*A computational framework for evaluating an edge-integrated,
multi-ramp construction model of the Great Pyramid of Giza.*

*npj Heritage Science*, 7 March 2026. [DOI 10.1038/s40494-026-02405-x](https://doi.org/10.1038/s40494-026-02405-x)

### Published article – Khafre

Rosell Roig, V.L. (2026)

*Geometric compatibility assessment of the integrated edge-ramp model based on architectural traces in Khafre’s pyramid.*

*npj Heritage Science*, 17 November 2026. [DOI 10.1038/s40494-026-03091-5](https://doi.org/10.1038/s40494-026-03091-5)

---

## 📝 License

MIT License. If you use this code in academic work, please cite the paper *“A computational framework for evaluating an edge-integrated, multi-ramp construction model of the Great Pyramid of Giza.”*
