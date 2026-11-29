package parity

@ParitySuite("combo-box-menu-appearance")
class ComboBoxMenuAppearanceCases {
    @ParityScenario("row") suspend fun row(writer:CaptureWriter)=MenuCases().capture(writer,false)
    @ParityScenario("change") suspend fun change(writer:CaptureWriter)=MenuCases().capture(writer,true)
    @ParityScenario("popup") suspend fun popup(writer:CaptureWriter)=ComboBoxCases().static(writer)
}
