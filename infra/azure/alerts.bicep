@description('Prefijo del entorno')
param environmentName string = 'shopdemo'

@description('Resource ID del Application Insights existente')
param appInsightsId string

@description('Correo opcional para notificaciones de alerta')
param alertEmail string = ''

resource actionGroup 'Microsoft.Insights/actionGroups@2023-01-01' = {
  name: '${environmentName}-alerts-ag'
  location: 'global'
  properties: {
    groupShortName: 'ShopDemoAG'
    enabled: true
    emailReceivers: empty(alertEmail) ? [] : [
      {
        name: 'OnCall'
        emailAddress: alertEmail
        useCommonAlertSchema: true
      }
    ]
  }
}

// Alerta 1: Errores HTTP 5xx (failed requests > 5 en 5 minutos)
resource high5xxAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: '${environmentName}-high-5xx-errors'
  location: 'global'
  properties: {
    description: 'ShopDemo: más de 5 errores de servidor (5xx) en 5 minutos'
    severity: 2
    enabled: true
    scopes: [appInsightsId]
    evaluationFrequency: 'PT1M'
    windowSize: 'PT5M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          name: 'FailedRequests'
          metricName: 'requests/failed'
          operator: 'GreaterThan'
          threshold: 5
          timeAggregation: 'Count'
          criterionType: 'StaticThresholdCriterion'
        }
      ]
    }
    actions: [{ actionGroupId: actionGroup.id }]
  }
}

// Alerta 2: Latencia alta (> 2000ms promedio en 5 minutos)
resource highLatencyAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: '${environmentName}-high-latency'
  location: 'global'
  properties: {
    description: 'ShopDemo: latencia promedio de peticiones superior a 2 segundos'
    severity: 3
    enabled: true
    scopes: [appInsightsId]
    evaluationFrequency: 'PT1M'
    windowSize: 'PT5M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          name: 'RequestDuration'
          metricName: 'requests/duration'
          operator: 'GreaterThan'
          threshold: 2000
          timeAggregation: 'Average'
          criterionType: 'StaticThresholdCriterion'
        }
      ]
    }
    actions: [{ actionGroupId: actionGroup.id }]
  }
}
