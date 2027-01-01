import MossCore
import SwiftUI

struct ReportsSheet: View {
    let insights: Insights
    @Environment(\.dismiss) private var dismiss
    @State private var cleared = false

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Privacy & Reports").font(.title2.bold())
            Text("Each report is optional and includes the platform and Moss version. Reports exclude feedback, email, pointer activity and screen contents.")
            if !insights.available {
                Text("Reporting is unavailable in this build. All three options are off.")
                    .foregroundStyle(.secondary)
            } else if let service = MossService.bundled {
                Text("Reports go to \(service.origin.absoluteString)").foregroundStyle(.secondary)
                if insights.paused {
                    Text("Reporting is paused while your pet is paused.").foregroundStyle(.secondary)
                }
            }
            Divider()
            option(.usage, "Usage", "Count launches, active time, Studio opens, companion choices and yarn starts. A random ID resets each month.")
            option(.errors, "Diagnostics", "Count handled drawing and login item errors by category. Error messages and file paths stay on your Mac.")
            option(.performance, "Performance", "Group startup, Studio opening and frame drawing times into ranges.")
            Divider()
            Text(cleared
                 ? "Cleared pending reports and the usage ID. Your choices are unchanged."
                 : "Turn an option off to discard its pending counts. Clearing local data leaves previously sent reports in place.")
                .foregroundStyle(.secondary)
                .frame(minHeight: 36, alignment: .top)
            HStack {
                Button("Clear Local Reports") {
                    insights.clear()
                    cleared = true
                }
                .disabled(!insights.available || insights.enabled.isEmpty)
                Spacer()
                Button("Done") { dismiss() }.keyboardShortcut(.defaultAction)
            }
        }
        .controlSize(.regular)
        .padding(22)
        .frame(width: 460)
        .fixedSize(horizontal: false, vertical: true)
    }

    private func option(_ category: Insights.Category, _ title: String, _ detail: String) -> some View {
        Toggle(isOn: Binding {
            insights.enabled.contains(category)
        } set: { value in
            insights.set(category, enabled: value)
            cleared = false
        }) {
            VStack(alignment: .leading, spacing: 4) {
                Text(title).fontWeight(.medium)
                Text(detail).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .toggleStyle(.switch)
        .disabled(!insights.available)
    }
}
