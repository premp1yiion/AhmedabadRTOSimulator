Drop your downloaded (and unzipped) 2020 Hyundai Creta 3D model here:
  - Supported formats: .fbx, .obj, .dae, .glb (if glTFast package is installed)
  - Put any accompanying textures folder (albedo, normal, metallic/roughness) right beside the model.

Then in Unity Editor click:
  RTO Simulator -> Import Creta Model From Assets/Models/Creta/

The importer will automatically:
  1. Check & scale to 4.30 m L x 1.79 m W x 1.635 m H (ground at Y = 0)
  2. Upgrade materials: Phantom Black clearcoat, real Fresnel AutoGlass, matte zero-reflection interior, chrome, rubber, HDR lamps (keeping all original textures & normal maps!)
  3. Detect & connect the 4 wheels (FL/FR/RL/RR) and steering wheel
  4. Fit WheelColliders, BoxCollider, FPP RHD anchor, chase camera & 3 mirrors
  5. Save Assets/Prefabs/Cars/RTO_Car_Creta_Black.prefab for the "Select Car" menu!

Tip: Keep polygon count around 30k-80k tris for steady 60 FPS.
Remember: Check model license (CC BY / Royalty-Free; avoid Editorial-only for commercial releases) and note Hyundai/Creta brand trademarks.
