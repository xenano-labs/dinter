import Foundation
import Vision

let screenshot = URL(fileURLWithPath: CommandLine.arguments[1])
let request = VNRecognizeTextRequest()
request.recognitionLanguages = ["en-US", "es-ES"]
try VNImageRequestHandler(url: screenshot).perform([request])

let text = (request.results ?? []).compactMap { $0.topCandidates(1).first?.string }
    .joined(separator: " ")
    .lowercased()
let hasOpenButton = text.contains("open document") || text.contains("abrir documento")
guard text.contains("dinter") && hasOpenButton else {
    print("The Dinter reader and its open button are not visible yet.")
    exit(1)
}
print("Dinter reader and its open button are visible.")
