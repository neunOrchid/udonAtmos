namespace neunOrchid.udonAtmos.Runtime
{
    public enum MenuTriggerMode
    {
        ExternalOrInteractOnly = 0, // 仅靠场景交互 / UI 按钮调用 ToggleMenu()
        SingleInput = 1,            // 单键触发（Use / Grab / Drop / Jump）
        VrHoldCombo = 2             // VR 组合键按住触发（例如 Grab + Use 保持 holdSeconds）
    }

    public enum MenuSingleInput
    {
        Use = 0,
        Grab = 1,
        Drop = 2,
        Jump = 3
    }
}