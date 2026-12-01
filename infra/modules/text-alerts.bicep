// Three log alerts for the shop's own texts (issue #338), checked every 15 minutes (~$0.50/month each). Deploy them only
// where texts are on (a Twilio Messaging Service is set): the third one fires when the reminder run is silent, which is what an
// environment without a Messaging Service looks like. The API logs these events with a text's kind and Twilio's error code
// only, never a phone number or the message.
// - send-failed: a text didn't go out or may not have (Twilio refused it or didn't answer), or a run that sends texts failed.
// - not-delivered: Twilio accepted a text but the carrier reported it undelivered or failed (error code in the trace).
// - reminders-silent: no reminder run in the last day. The worker runs every 5 minutes while the shop is open (a day with no hours uses 7 am to 7 pm), so it runs every day.
//   Only where the apps are always on: a Free-plan app sleeps when idle, and a sleeping worker logs nothing.

param envName string
param location string
param workspaceId string
param actionGroupId string
param isAlwaysOn bool
param tags object

var sendFailedQuery = '''
AppTraces
| where _ResourceId has 'APP_INSIGHTS'
| where tostring(Properties.EventName) in ('TextUnreachable', 'TextRefused', 'RemindersFailed', 'AnnouncementTextsFailed', 'BookingTextNotHandled', 'NewsConfirmationNotHandled')
| project TimeGenerated, EventName = tostring(Properties.EventName), Message
'''

var notDeliveredQuery = '''
AppTraces
| where _ResourceId has 'APP_INSIGHTS'
| where tostring(Properties.EventName) == 'TextNotDelivered'
| project TimeGenerated, Message
'''

var remindersSilentQuery = '''
AppTraces
| where _ResourceId has 'APP_INSIGHTS'
| where tostring(Properties.EventName) == 'RemindersRan'
| summarize Runs = count()
'''

var rules = [
  {
    name: 'send-failed'
    displayName: 'A text message failed to send (${envName})'
    description: 'A booking, reminder or announcement text didn\'t go out, or may not have. Twilio either refused it or never answered; the error code is in the log. If Twilio never answered, the text may still have arrived, so it is not sent again. To check, find its record under confirmations/, reminders/ or announcement-sends/ in the content storage.'
    severity: 2
    query: sendFailedQuery
    evaluationFrequency: 'PT15M'
    windowSize: 'PT15M'
    timeAggregation: 'Count'
    metricMeasureColumn: null
    operator: 'GreaterThan'
    threshold: 0
  }
  {
    name: 'not-delivered'
    displayName: 'A text message wasn\'t delivered (${envName})'
    description: 'Twilio sent a text, but the phone company reported it as undelivered or failed, for example a landline or a blocked number. The error code is in the log, and the message\'s own record is in the month\'s file under messages/ in the content storage.'
    severity: 3
    query: notDeliveredQuery
    evaluationFrequency: 'PT15M'
    windowSize: 'PT15M'
    timeAggregation: 'Count'
    metricMeasureColumn: null
    operator: 'GreaterThan'
    threshold: 0
  }
  {
    name: 'reminders-silent'
    displayName: 'Reminder texts aren\'t running (${envName})'
    description: 'The reminder worker hasn\'t checked for reminders in over a day. While the shop is open it checks every 5 minutes, so it is stopped or stuck and no reminders are going out. Check the API app\'s health and logs. It can also fire once for a day after a first deploy.'
    severity: 2
    query: remindersSilentQuery
    evaluationFrequency: 'PT1H'
    windowSize: 'P1D'
    timeAggregation: 'Total'
    metricMeasureColumn: 'Runs'
    operator: 'LessThan'
    threshold: 1
  }
]

resource alerts 'Microsoft.Insights/scheduledQueryRules@2023-12-01' = [
  for rule in rules: if (isAlwaysOn || rule.name != 'reminders-silent') {
    name: 'alert-ttb-text-${rule.name}-${envName}-${location}'
    location: location
    tags: tags
    properties: {
      displayName: rule.displayName
      description: rule.description
      severity: rule.severity
      enabled: true
      scopes: [
        workspaceId
      ]
      evaluationFrequency: rule.evaluationFrequency
      windowSize: rule.windowSize
      criteria: {
        allOf: [
          {
            query: replace(rule.query, 'APP_INSIGHTS', 'ai-ttb-${envName}-${location}')
            timeAggregation: rule.timeAggregation
            metricMeasureColumn: rule.metricMeasureColumn
            operator: rule.operator
            threshold: rule.threshold
            failingPeriods: {
              numberOfEvaluationPeriods: 1
              minFailingPeriodsToAlert: 1
            }
          }
        ]
      }
      actions: {
        actionGroups: [
          actionGroupId
        ]
      }
    }
  }
]
