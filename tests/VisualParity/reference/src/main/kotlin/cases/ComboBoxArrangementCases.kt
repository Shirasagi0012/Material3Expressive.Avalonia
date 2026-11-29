package parity

@ParitySuite("combo-box-item-arrangement")
class ComboBoxArrangementCases {
    @ParityScenario("row") suspend fun row(writer:CaptureWriter)=MenuCases().capture(writer,false)
    @ParityScenario("change") suspend fun change(writer:CaptureWriter)=MenuCases().capture(writer,true)
}
