# 项目目录结构

```text
Assets/neunOrchid/udonAtmos/
├── Branding/                               #
│   ├── Cinzel-VariableFont_wght.ttf        #
│   ├── Logo_Dark.png                       #
│   ├── Logo_Light.png                      #
│   ├── OFL.txt.txt                         #
│   ├── ShipporiMincho-Regular.ttf          #
│   ├── SourceHanSerifCN-Regular-1.otf      #
│   └── UA_Stitched_Compare.png             #
├── Editor/                                 #
│   ├── Drama/                              #
│   │   ├── DramaSceneBuildInjector.cs      #
│   │   ├── DramaSceneBuildMenu.cs          #
│   │   ├── UdonAtmosMenuAutoSetup.cs       #
│   │   └── UdonAtmosMenuSystemEditor.cs    #
│   ├── Grass/                              #
│   │   ├── GrassFieldBuildService.cs       #
│   │   └── UdonAtmosGrassBuilder.cs        #
│   ├── Installer/                          #
│   │   ├── UdonAtmosEditorBackend.cs       #
│   │   └── UdonAtmosInstaller.cs           #
│   ├── Shared/                             #
│   │   ├── UdonAtmosEditorUI.cs            #
│   │   └── UdonAtmosL10n.cs                #
│   ├── Tuner/                              #
│   │   ├── UdonAtmosControls.cs            #
│   │   ├── UdonAtmosDrama.cs               #
│   │   ├── UdonAtmosTuner.cs               #
│   │   └── UdonAtmosWindController.cs      #
│   └── Wind/                               #
│       ├── UdonAtmosWindFieldBaker.cs      #
│       └── WindFieldBakeService.cs         #
├── Generated/                              #
│   ├── Grass/                              #
│   │   ├── Mat_UdonAtmos_GrassField.mat    #
│   │   └── M_UdonAtmos_GrassField.asset    #
│   ├── Materials/                          #
│   │   └── M_01_WindFlowPlane.mat          #
│   ├── M_UdonAtmos_RainStreaks.mat         #
│   ├── M_UdonAtmos_Sky.mat                 #
│   ├── T_UdonAtmos_WindFlowDir.png         #
│   ├── T_UdonAtmos_WindFlowDir_000.png     #
│   ├── T_UdonAtmos_WindFlowDir_045.png     #
│   ├── T_UdonAtmos_WindFlowDir_090.png     #
│   ├── T_UdonAtmos_WindFlowDir_135.png     #
│   ├── T_UdonAtmos_WindFlowDir_180.png     #
│   ├── T_UdonAtmos_WindFlowDir_225.png     #
│   ├── T_UdonAtmos_WindFlowDir_270.png     #
│   ├── T_UdonAtmos_WindFlowDir_315.png     #
│   ├── UdonAtmos_Drama.json                #
│   └── WindField_Meta.json                 #
├── Runtime/                                #
│   ├── Clouds/                             #
│   │   └── Shaders/                        #
│   │       └── udonAtmos_Clouds.cginc      #
│   ├── Core/                               #
│   │   └── Shaders/                        #
│   │       └── udonAtmos_Core.cginc        #
│   ├── Drama/                              #
│   │   ├── UdonAtmosDramaRunner.cs         #
│   │   ├── UdonAtmosEasterEggNote.cs       #
│   │   ├── UdonAtmosMenuEnums.cs           #
│   │   ├── UdonAtmosMenuSystem.asset       #
│   │   └── UdonAtmosMenuSystem.cs          #
│   ├── Grass/                              #
│   │   └── Shaders/                        #
│   │       └── udonAtmos_LowPolyGrass.shader  #
│   ├── Sky/                                #
│   │   └── Shaders/                        #
│   │       └── udonAtmos_Sky.shader        #
│   ├── Time/                               #
│   │   └── Scripts/                        #
│   │       ├── UdonAtmosTime.asset         #
│   │       └── UdonAtmosTime.cs            #
│   ├── Weather/                            #
│   │   ├── Scripts/                        #
│   │   │   ├── UdonAtmosWeather.asset      #
│   │   │   └── UdonAtmosWeather.cs         #
│   │   └── Shaders/                        #
│   │       └── udonAtmos_RainStreaks.shader  #
│   └── Wind/                               #
│       ├── Scripts/                        #
│       │   ├── UdonAtmosWind.asset         #
│       │   └── UdonAtmosWind.cs            #
│       └── Shaders/                        #
│           └── udonAtmos_WindHeatmap.shader  #
├── .gitattributes                          #
├── .gitignore                              #
├── LICENSE                                 #
├── Readme.txt                              #
└── Xample.unity                            #
```
