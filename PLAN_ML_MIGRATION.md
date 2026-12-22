# Nayt1 ML Migration Plan
## Template Matching → AI/ML-Based Recognition

**Project**: Nayt1 (Windows Forms, .NET Framework 4.8)
**Current Approach**: Pixel difference matching (Finder.cs), glyph recognition via shape features (Hud.cs), color/pattern detection (IsTargeted)
**Target**: AI/ML-based recognition with hybrid coexistence

---

## 1. ML Model Recommendations for Windows .NET

Given .NET Framework 4.8 and Windows Forms performance constraints, here are the viable options:

### **Primary Recommendation: ONNX Runtime**
- **Why**: Pre-trained models from Python (PyTorch/TensorFlow) can be exported to ONNX format and run directly in .NET
- **NuGet**: `Microsoft.ML.OnnxRuntime` (or `Microsoft.ML.OnnxRuntimePackage` for the full package)
- **Inference speed**: Optimized for CPU, typically 1-5ms for small models on modern hardware
- **Model sizes**: Tiny models (LeNet-300-1000, MNIST lenet) are ~100KB-500KB
- **Compatibility**: Works with .NET Framework 4.8+, no native runtime conflicts

### **Secondary: ML.NET**
- **Pros**: Native .NET, Model Builder for GUI-free training
- **Cons**: Model inference requires ML.NET runtime, smaller ecosystem for onnx compatibility, heavier overhead for tiny models
- **Best for**: Classical ML (classification/regression), not ideal for tiny image classification

### **Third: TensorFlow.NET**
- **Pros**: Direct TensorFlow access, flexible
- **Cons**: Heavyweight, .NET Core 3.1+ primarily, compatibility issues with .NET Framework 4.8, larger deployment footprint
- **Verdict**: Skip for this project

### **Model Architecture Suggestions for Tiny Glyphs (6x9 pixels):**

| Model Type | Input Size | Parameters | Inference Time | Suitability |
|---|---|---|---|---|
| LeNet-5 (tiny) | 32x32 | ~60K | 2-8 ms | Good, but overkill for 6x9 |
| SqueezeCNN | 28x28 | ~3K | 1-3 ms | Excellent for small digits |
| MobileNetV1 tiny | 224x224 | ~300K | 10-30 ms | Too heavy |
| DenseNet (1 layer) | 6x9 flat | ~500 | <1 ms | Simplest, may work |
| ONNX MNIST | 28x28 | ~23K | 1-3 ms | Need resize from 6x9→28x28 |

**Recommendation**: Use a tiny SqueezeCNN-like model or even a single-layer NN with feature engineering. The 6x9 glyph size is extremely small - consider simple feature extraction + lightweight classifier instead of full CNN.

---

## 2. Feature Extraction: From `Shape()` to NN Feature Extraction

### Current `Shape()` Method (Hud.cs:237-255):
- Extracts 16 ink-density features (4x4 grid, each count/16.0 ∈ [0,1])
- Extracts 1 aspect ratio feature (width/height × 100 as gri ton)
- Total: 17 double features
- Used with Euclidean-like distance against digit bitmaps

### NN-Based Feature Extraction Approach:

#### Option A: Learn Feature Mapping (Recommended)
Instead of raw ink counts, train a small NN that takes the 17 features as input and outputs a classification probability distribution.

```
Input: 17 features (from Shape()) + optional normalization features
Hidden: 1 Dense layer with ReLU (8-16 neurons)
Output: 10 probabilities (digits 0-9) + aspect penalty term
```

#### Option B: End-to-End Image NN
Flatten the 6x9=54 pixel image (or 6x9x3=162 BGR values) and feed to:
- Single Dense layer: 54→10 neurons with softmax
- Or 2-layer: 54→16→10
- Requires normalized input (binarized or grayscale scaled to [0,1])

#### Option C: Hybrid - NN + Traditional
Keep Shape() features, but use NN to learn the scoring function:
- Traditional: `score = sum(|shape - digit_shape|) / count + aspect_penalty`
- ML: `probability = NN(shape_features)`
- Combine: `final_score = λ * traditional + (1-λ) * ml_probability`

**My Recommendation**: Start with **Option A** - feed the existing 17 Shape() features into a tiny NN. This preserves the current feature extraction pipeline while adding learning capacity. The aspect ratio feature is particularly valuable and should be retained.

---

## 3. Training Data Collection from RuneScreens

### Data Collection Strategy:

#### Step 1: Screen Capture Pipeline
1. Launch RuneScape (or use existing bot replays)
2. Capture full-screen bitmaps at various resolutions/scales
3. Save glyph regions with labels

#### Step 2: Glyph Labeling
**Level glyphs** (Lv1-Lv83): 
- Each level has a unique 2-glyph pattern (e.g., Lv54 = "5" and "4")
- Need ~50+ examples per level for variation (different screen positions, lighting)

**Digit glyphs** (0-9):
- Extract from EXP bar, level display
- Save with variations: different fonts, anti-aliasing levels, color intensities

#### Step 3: Augmentation (Critical for small dataset)
- Rotation: ±5° (glyphs are small, rotation changes pixel alignment significantly)
- Scaling: 90%-110%
- Noise: Add ±10% pixel value jitter
- Brightness: ±20% color shift
- Position jitter: ±1-2 pixels

#### Step 4: Dataset Structure
```
TrainingData/
  level/
    Lv01.png, Lv02.png, ... (50+ per level)
  digits/
    0.png, 1.png, ..., 9.png (100+ each)
  exp/
    exp00.png, exp01.png, ... (EXP values 0-99%)
```

#### Step 5: Labels Format
- For digits: integer 0-9
- For levels: integer 1-83

#### Data Collection Tools:
- **Manual**: Use PrintScreen, paste into Paint, save region
- **Semi-automated**: Crop via Finder/Hud, save with hotkey
- **Automated**: Hook into game rendering, save frames with known state

**Minimum dataset size**: 500 labeled examples for decent generalization with NN
**Target dataset size**: 2000+ examples for robust recognition

---

## 4. Inference Integration: Running ML on Live Game Screens

### Performance Considerations for Windows Forms:

#### 4.1 Model Loading (One-time)
```csharp
// ONNX Runtime example
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

var session = new InferenceSession("digit-recognizer.onnx");
// Input name: "input", Output name: "output"
```

#### 4.2 Pre-processing (Per-glyph, ~0.5ms)
```csharp
// 1. Extract glyph bitmap (6x9 or scaled)
// 2. Convert to grayscale if model expects it
// 3. Normalize pixel values to [0,1] or [-1,1]
// 4. Flatten to 1D array or reshape to (1,1,6,9) or (1,1,28,28)

// Example normalization:
var pixels = new float[54]; // 6x9
for (int i = 0; i < 54; i++) 
    pixels[i] = glyphBitmap.Data[i] / 255.0f; // assuming 0-255 input
```

#### 4.3 Inference (Per-glyph, ~1-3ms)
```csharp
var input = new DenseTensor<float>(pixels, new[] { 1, 54 }); // batch=1, features=54
var output = session.Run(new[] { input }, new[] { "output" });
var probabilities = output.First().AsSpan<float>(); // 10 values
var predicted = probabilities.ToList().IndexOf(max);
```

#### 4.4 Batch Processing (Optional)
- Process multiple glyphs in one inference if they're contiguous
- For HUD: typically 2-3 glyphs (level + exp digits), batch of 3 is trivial

#### 4.5 Memory Management
- Keep ONNX session static/singleton
- Avoid GC pressure: pre-allocate input/output tensors
- Release bitmaps ASAP after inference

#### 4.6 Threading
- inference can run on UI thread (fast enough) or background thread
- For live game: UI thread is fine if inference < 5ms
- Use `Dispatcher.Invoke` if needed for WinForms

---

## 5. Comparison: Traditional Matching vs ML-Based Recognition

| Metric | Traditional (Current) | ML-Based (Proposed) |
|---|---|---|
| **Accuracy (controlled)** | 85-95% ideal conditions | 90-98% with good training data |
| **Accuracy (varied)** | 60-70% (noise, scale, rotation) | 80-95% (with augmentation) |
| **Inference Time** | 0.1-0.5ms (pixel ops) | 1-5ms (NN inference) |
| **Model Size** | Zero (hardcoded templates) | 50KB-500KB (ONNX model) |
| **Training Required** | None | 1-2 hours data collection + 10min training |
| **Robustness to Rotation** | Poor (needs multi-scale search) | Good (with rotation augmentation) |
| **Robustness to Noise** | Moderate (threshold-dependent) | Good (learned features) |
| **Feature Interpretability** | High (ink counts, ratios) | Low (black-box probabilities) |
| **Deployment Complexity** | Zero | Medium (model + ONNX Runtime) |
| **Incremental Learning** | Easy (adjust thresholds) | Hard (retrain model) |

**Key Insight**: Traditional matching is faster but brittle. ML is slower but more robust. The hybrid approach gets the best of both.

---

## 6. Step-by-Step Migration Strategy (Hybrid Approach)

### **Phase 0: Foundation (Weeks 1-2)**
- [ ] Add ONNX Runtime NuGet package
- [ ] Create `MlGlyphRecognizer` class library project
- [ ] Export tiny model from Python (or create synthetic training)
- [ ] Verify ONNX inference works in .NET Framework 4.8

### **Phase 1: Hybrid Layer (Weeks 2-3)**
- [ ] Create `IGlyphRecognizer` interface with `Recognize(Glyph glyph) → int?`
- [ ] Implement `TraditionalGlyphRecognizer` (wrap existing Shape()+Recognize())
- [ ] Implement `MlGlyphRecognizer` (ONNX inference)
- [ ] Create `HybridGlyphRecognizer` that:
  - Tries traditional first (fast path)
  - If confidence < threshold, falls back to ML
  - Or combines both scores: `final = 0.7 * traditional + 0.3 * ml`

### **Phase 2: Hud.cs Integration (Weeks 3-4)**
- [ ] Modify `Hud.Recognize()` to use `IGlyphRecognizer` instead of direct Shape()/Recognize()
- [ ] Add fallback logic: if ML fails, try traditional
- [ ] Update `Hud.Exp()` and `Hud.Level()` to use new recognizer
- [ ] Add performance monitoring (timing each recognizer call)

### **Phase 3: Finder.cs Integration (Weeks 4-5)**
- [ ] Create `IFeatureMatcher` interface
- [ ] Implement `TraditionalFeatureMatcher` (Window() + Shape())
- [ ] Implement `MlFeatureMatcher` (optional, for full-screen patterns)
- [ ] Add hybrid decision in Finder.Window()

### **Phase 4: IsTargeted.cs (Weeks 5-6)**
- [ ] Color/pattern detection stays traditional (fast, well-understood)
- [ ] Optional: ML enhancement for marker detection in noisy conditions
- [ ] Keep existing logic as primary, ML as secondary confirmation

### **Phase 5: Testing & Optimization (Weeks 6-7)**
- [ ] Create test harness with captured RuneScape screens
- [ ] Measure accuracy traditional vs ML vs hybrid
- [ ] Tune thresholds and weights
- [ ] Profile performance on target hardware
- [ ] Bug fixes and edge case handling

### **Phase 6: Production Release (Week 8)**
- [ ] Feature flag to toggle ML on/off
- [ ] Default: traditional mode (safe fallback)
- [ ] Option to enable ML in settings
- [ ] Release notes documenting changes

---

## Integration Architecture

### New Interfaces to Add:

```csharp
// IGlyphRecognizer.cs - for digit/level character recognition
public interface IGlyphRecognizer {
    int? Recognize(Bitmap glyphBitmap); // returns null if uncertain
}

// IFeatureMatcher.cs - for template matching enhancement
public interface IFeatureMatcher {
    Match? Match(Bitmap frame, string templateName, double[] scales);
    Match? MatchWithFeatures(Bitmap frame, string templateName, double[] scales);
}
```

### HybridSelector Pattern:

```csharp
public static class RecognitionSelector {
    // Decision logic based on:
    // - Current system load
    - Confidence thresholds
    - User settings (ML enabled/disabled)
    - Failure count (if traditional fails repeatedly, try ML)
}
```

### Performance Guardrails:

```csharp
// Per-glyph timing and fallback
stopwatch.Start();
int? mlResult = mlRecognizer.Recognize(glyph);
stopwatch.Stop();
double mlTime = stopwatch.Elapsed.TotalMilliseconds;

if (mlTime > 5 || mlResult == null) {
    // Fall back to traditional
    int? traditionalResult = traditionalRecognizer.Recognize(glyph);
    // ...
}
```

---

## Overflow & Performance Management

### 6.1 Calculation Overflow Prevention

**Current code uses `unchecked` in some places** (IsTargeted.cs line 198). For ML work:

```csharp
// Safe tensor creation - always use checked or explicit ranges
var pixels = new float[54];
for (int i = 0; i < 54; i++) {
    byte byteVal = glyphBitmap.Data[i];
    pixels[i] = byteVal / 255.0f; // Safe: byte→float, no overflow
}
```

**Key overflow points to watch**:
- Pixel value sums: Use `long` or `checked` context
- Feature vector calculations: Normalize before NN input
- Tensor dimensions: Verify at runtime, not compile time

### 6.2 Memory Management

```csharp
// Use ArrayPool for tensor creation (reduces GC pressure)
var pool = ArrayPool<float>.Shared;
var pixels = pool.Rent(54);
// ... use pixels ...
pool.Return(pixels);

// Or better: reuse a pooled tensor
static readonly float[] inputBuffer = new float[54];
// Each call: fill inputBuffer, then run inference
```

### 6.3 CPU Feature Detection

```csharp
// ONNX Runtime will use optimized paths automatically
// But we can hint at construction:
var sessionOptions = new SessionOptions();
sessionOptions.EnableCpuMemArena = true; // reduces allocations
sessionOptions.IntraOpNumThreads = Environment.ProcessorCount;
```

### 6.4 Warm-Up Phase

Run 3-5 dummy inferences on app startup to:
- Load model into CPU cache
- JIT compile any hot paths
- Establish baseline performance

---

## Migration Risk Assessment

| Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|
| Model performs poorly on real screens | Medium | High | Collect diverse training data; use hybrid fallback |
| Inference too slow for live game | Medium | High | Use tiny model; optimize pre/post-processing; profile early |
| Breaking existing functionality | Low | High | Keep traditional as default; feature flag; comprehensive tests |
| Memory leaks from ONNX objects | Medium | Medium | Use `using` statements; dispose sessions; pool tensors |
| Resolution/scale handling breaks | Medium | Medium | Test at multiple scales (0.75x, 1x, 1.25x, 1.5x); add scale normalization |
| Windows Forms UI freeze during inference | Low | High | Keep inference < 5ms; offload to background thread if needed |

---

## Immediate Next Steps

1. **Install ONNX Runtime NuGet**: `Microsoft.NET.Sdk.Microsoft.NET.ML.OnnxRuntime`
2. **Train/export tiny model**: Use Python to train on synthetic 6x9 digit data, export to ONNX
3. **Create test console app**: Verify ONNX → .NET Framework 4.8 inference works
4. **Modify Hud.cs**: Add `IGlyphRecognizer` interface, keep existing code working alongside
5. **Run hybrid experiments**: Compare traditional vs ML accuracy on same test images

**Success Criteria**:
- ML recognizer achieves ≥90% accuracy on held-out test set
- Hybrid system matches or exceeds traditional-only accuracy
- Inference time < 5ms per glyph on target hardware
- No runtime errors on any supported Windows configuration
- Traditional mode can be re-enabled at any time (feature flag)